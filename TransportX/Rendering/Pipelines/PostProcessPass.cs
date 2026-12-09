using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

using TransportX.Environment;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class PostProcessPass : IRenderPass
    {
        private const int ReadbackSlotCount = 2;
        private const uint LuminanceReadbackOffset = 0;
        private const uint DepthReadbackOffset = 8;
        private const uint ReadbackBufferSize = 16;


        private readonly RenderResourceSet Resources;

        private readonly GPUSampler Sampler;

        private readonly GPUComputePipeline LuminanceHistogramPipeline;
        private readonly GPUComputePipeline LuminanceAveragePipeline;

        private readonly GPUGraphicsPipeline DeferredLightingPipeline;
        private readonly GPUGraphicsPipeline ExtractPipeline;
        private readonly GPUGraphicsPipeline DownsamplePipeline;
        private readonly GPUGraphicsPipeline UpsamplePipeline;
        private readonly GPUGraphicsPipeline CompositePipeline;
        private readonly GPUGraphicsPipeline FxaaPipeline;

        private readonly GPUTransferBuffer[] ReadbackBuffers = new GPUTransferBuffer[ReadbackSlotCount];
        private readonly GPUFence?[] ReadbackFences = new GPUFence?[ReadbackSlotCount];

        private int WriteSlotIndex = 0;
        private int PendingReadbackSlot = -1;
        private bool IsExposureInitialized = false;
        private float Exposure = 1;

        public float? CenterDepth { get; private set; } = null;
        public bool HasPendingReadback => 0 <= PendingReadbackSlot;

        public PostProcessPass(RenderResourceSet resources)
        {
            Resources = resources;
            GPUDevice device = Resources.Context.Device;

            Sampler = new GPUSampler(device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
            });

            LuminanceHistogramPipeline = ShaderFactory.CreateComputePipeline(device, "PostProcess.LuminanceHistogramCS.hlsl", "main");
            LuminanceAveragePipeline = ShaderFactory.CreateComputePipeline(device, "PostProcess.LuminanceAverageCS.hlsl", "main");

            using GPUShader vertexShader = ShaderFactory.CreateGraphicsShader(device, "PostProcess.VS.hlsl", "main", ShaderCross.ShaderStage.Vertex);

            SDL.GPUColorTargetBlendState upsampleBlend = new()
            {
                SrcColorBlendFactor = SDL.GPUBlendFactor.ConstantColor,
                DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusConstantColor,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.Zero,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                EnableBlend = true,
            };

            DeferredLightingPipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.DeferredLightingPS.hlsl", SDL.GPUTextureFormat.R11G11B10UFloat, default);
            ExtractPipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.ExtractPS.hlsl", SDL.GPUTextureFormat.R11G11B10UFloat, default);
            DownsamplePipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.DownsamplePS.hlsl", SDL.GPUTextureFormat.R11G11B10UFloat, default);
            UpsamplePipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.UpsamplePS.hlsl", SDL.GPUTextureFormat.R11G11B10UFloat, upsampleBlend);
            CompositePipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.CompositePS.hlsl", SDL.GPUTextureFormat.R8G8B8A8Unorm, default);
            FxaaPipeline = CreateFullscreenPipeline(device, vertexShader, "PostProcess.FxaaPS.hlsl", Resources.Context.SwapchainFormat, default);

            for (int i = 0; i < ReadbackSlotCount; i++)
            {
                ReadbackBuffers[i] = new GPUTransferBuffer(device, new SDL.GPUTransferBufferCreateInfo()
                {
                    Usage = SDL.GPUTransferBufferUsage.Download,
                    Size = ReadbackBufferSize,
                });
            }
        }

        private static unsafe GPUGraphicsPipeline CreateFullscreenPipeline(
            GPUDevice device,
            GPUShader vertexShader,
            string fragmentShaderName,
            SDL.GPUTextureFormat colorFormat,
            in SDL.GPUColorTargetBlendState blendState)
        {
            using GPUShader fragmentShader = ShaderFactory.CreateGraphicsShader(device, fragmentShaderName, "main", ShaderCross.ShaderStage.Fragment);

            SDL.GPUColorTargetDescription colorTargetDesc = new()
            {
                Format = colorFormat,
                BlendState = blendState,
            };

            SDL.GPUGraphicsPipelineCreateInfo pipelineInfo = new()
            {
                VertexShader = vertexShader.Handle,
                FragmentShader = fragmentShader.Handle,
                VertexInputState = default,
                PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                RasterizerState = new SDL.GPURasterizerState()
                {
                    FillMode = SDL.GPUFillMode.Fill,
                    CullMode = SDL.GPUCullMode.None,
                    FrontFace = SDL.GPUFrontFace.Clockwise,
                },
                MultisampleState = new SDL.GPUMultisampleState()
                {
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                },
                DepthStencilState = new SDL.GPUDepthStencilState()
                {
                    EnableDepthTest = false,
                    EnableDepthWrite = false,
                    EnableStencilTest = false,
                },
                TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo()
                {
                    ColorTargetDescriptions = (nint)(&colorTargetDesc),
                    NumColorTargets = 1,
                    HasDepthStencilTarget = false,
                },
            };

            nint handle = SDL.CreateGPUGraphicsPipeline(device.Handle, pipelineInfo);
            if (handle == nint.Zero)
            {
                throw new InvalidOperationException($"ポストプロセスパイプライン '{fragmentShaderName}' の作成に失敗しました: {SDL.GetError()}");
            }
            return new GPUGraphicsPipeline(device, handle);
        }

        public void Dispose()
        {
            Sampler.Dispose();

            for (int i = 0; i < ReadbackSlotCount; i++)
            {
                ReadbackFences[i]?.Dispose();
                ReadbackFences[i] = null;
                ReadbackBuffers[i]?.Dispose();
            }

            LuminanceHistogramPipeline.Dispose();
            LuminanceAveragePipeline.Dispose();

            DeferredLightingPipeline.Dispose();
            ExtractPipeline.Dispose();
            DownsamplePipeline.Dispose();
            UpsamplePipeline.Dispose();
            CompositePipeline.Dispose();
            FxaaPipeline.Dispose();
        }

        public void SetReadbackFence(GPUFence fence)
        {
            if (PendingReadbackSlot < 0)
            {
                throw new InvalidOperationException("保留中のリードバックスロットが存在しません。");
            }

            ReadbackFences[PendingReadbackSlot]?.Dispose();
            ReadbackFences[PendingReadbackSlot] = fence;
            PendingReadbackSlot = -1;
        }

        public unsafe void Execute(in RenderPassContext context, WorldBase world)
        {
            PostProcessingBuffer? buffer = Resources.Context.PostProcessingBuffer;
            if (buffer is null) return;

            GPUDevice device = Resources.Context.Device;
            GPUCommandBuffer cmd = Resources.Context.CommandBuffer;

            // 1. Deferred Lighting
            {
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = buffer.ResolvedHdrBuffer.Texture.Handle,
                    LoadOp = SDL.GPULoadOp.DontCare,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, DeferredLightingPipeline.Handle);
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = buffer.Size.Width,
                    H = buffer.Size.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });

                Span<nint> storageTextures = stackalloc nint[3];
                storageTextures[(int)ShaderSlots.DeferredLighting.Ambient] = buffer.AmbientBuffer.Texture.Handle;
                storageTextures[(int)ShaderSlots.DeferredLighting.Directional] = buffer.DirectionalBuffer.Texture.Handle;
                storageTextures[(int)ShaderSlots.DeferredLighting.RawShadow] = buffer.RawShadowDepthBuffer.Texture.Handle;
                SDL.BindGPUFragmentStorageTextures(renderPass.Handle, 0, storageTextures, 3);

                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }


            // 2. Luminance Extraction (Compute Shader Histogram)
            {
                SDL.GPUStorageBufferReadWriteBinding histogramBinding = new()
                {
                    Buffer = buffer.HistogramBuffer.Handle,
                    Cycle = 0,
                };
                GPUComputePass computePass = new(SDL.BeginGPUComputePass(cmd.Handle, [], 0, [histogramBinding], 1));
                SDL.BindGPUComputePipeline(computePass.Handle, LuminanceHistogramPipeline.Handle);

                Span<nint> storageTextures = stackalloc nint[2];
                storageTextures[(int)ShaderSlots.LuminanceHistogram.Hdr] = buffer.ResolvedHdrBuffer.Texture.Handle;
                storageTextures[(int)ShaderSlots.LuminanceHistogram.RawShadowDepth] = buffer.RawShadowDepthBuffer.Texture.Handle;
                SDL.BindGPUComputeStorageTextures(computePass.Handle, 0, storageTextures, 2);

                uint groupsX = (uint)(((buffer.Size.Width + 1) / 2 + 15) / 16);
                uint groupsY = (uint)(((buffer.Size.Height + 1) / 2 + 15) / 16);
                SDL.DispatchGPUCompute(computePass.Handle, groupsX, groupsY, 1);
                SDL.EndGPUComputePass(computePass.Handle);
            }

            {
                SDL.GPUStorageTextureReadWriteBinding luminanceBinding = new()
                {
                    Texture = buffer.LuminanceBuffer.Handle,
                    MipLevel = 0,
                    Layer = 0,
                    Cycle = 0,
                };
                SDL.GPUStorageBufferReadWriteBinding histogramBinding = new()
                {
                    Buffer = buffer.HistogramBuffer.Handle,
                    Cycle = 0,
                };
                GPUComputePass computePass = new(SDL.BeginGPUComputePass(cmd.Handle, [luminanceBinding], 1, [histogramBinding], 1));
                SDL.BindGPUComputePipeline(computePass.Handle, LuminanceAveragePipeline.Handle);
                SDL.DispatchGPUCompute(computePass.Handle, 1, 1, 1);
                SDL.EndGPUComputePass(computePass.Handle);
            }

            // Readback the oldest slot (WriteSlotIndex) if completed, then reuse it for this frame
            EnvironmentProfile environment = world.DefaultEnvironment;
            GPUFence? completedFence = ReadbackFences[WriteSlotIndex];
            if (completedFence is not null && SDL.QueryGPUFence(device.Handle, completedFence.Handle))
            {
                nint mapped = SDL.MapGPUTransferBuffer(device.Handle, ReadbackBuffers[WriteSlotIndex].Handle, false);
                try
                {
                    ReadOnlySpan<byte> readbackData = new(mapped.ToPointer(), (int)ReadbackBufferSize);
                    float sceneLuminanceLog = (float)MemoryMarshal.Read<Half>(readbackData[(int)LuminanceReadbackOffset..]);
                    ReadOnlySpan<Half> depthPixel = MemoryMarshal.Cast<byte, Half>(readbackData.Slice((int)DepthReadbackOffset, sizeof(Half) * 2));
                    float rawDepth = (float)depthPixel[1];
                    CenterDepth = float.IsFinite(rawDepth) && 0 < rawDepth ? rawDepth : null;

                    float targetExposure = float.Clamp(environment.Exposure.Key / (float.Exp(sceneLuminanceLog) + 0.0001f), environment.Exposure.Min, environment.Exposure.Max);
                    if (!IsExposureInitialized)
                    {
                        Exposure = targetExposure;
                        IsExposureInitialized = true;
                    }
                    else
                    {
                        float adaptationSpeed = Exposure < targetExposure ? environment.Exposure.DarkAdaptationSpeed : environment.Exposure.LightAdaptationSpeed;
                        Exposure = float.Lerp(Exposure, targetExposure, float.Min(1, (float)context.Elapsed.TotalSeconds * adaptationSpeed));
                    }
                }
                finally
                {
                    SDL.UnmapGPUTransferBuffer(device.Handle, ReadbackBuffers[WriteSlotIndex].Handle);
                }

                completedFence.Dispose();
                ReadbackFences[WriteSlotIndex] = null;
            }

            PendingReadbackSlot = -1;
            if (ReadbackFences[WriteSlotIndex] is null)
            {
                GPUCopyPass copyPass = new(SDL.BeginGPUCopyPass(cmd.Handle));
                SDL.DownloadFromGPUTexture(
                    copyPass.Handle,
                    new SDL.GPUTextureRegion()
                    {
                        Texture = buffer.LuminanceBuffer.Handle,
                        MipLevel = 0,
                        Layer = 0,
                        X = 0,
                        Y = 0,
                        Z = 0,
                        W = 1,
                        H = 1,
                        D = 1,
                    },
                    new SDL.GPUTextureTransferInfo()
                    {
                        TransferBuffer = ReadbackBuffers[WriteSlotIndex].Handle,
                        Offset = LuminanceReadbackOffset,
                        PixelsPerRow = 1,
                        RowsPerLayer = 1,
                    });

                uint centerX = (uint)(buffer.Size.Width / 2);
                uint centerY = (uint)(buffer.Size.Height / 2);
                SDL.DownloadFromGPUTexture(
                    copyPass.Handle,
                    new SDL.GPUTextureRegion()
                    {
                        Texture = buffer.RawShadowDepthBuffer.Texture.Handle,
                        MipLevel = 0,
                        Layer = 0,
                        X = centerX,
                        Y = centerY,
                        Z = 0,
                        W = 1,
                        H = 1,
                        D = 1,
                    },
                    new SDL.GPUTextureTransferInfo()
                    {
                        TransferBuffer = ReadbackBuffers[WriteSlotIndex].Handle,
                        Offset = DepthReadbackOffset,
                        PixelsPerRow = 1,
                        RowsPerLayer = 1,
                    });
                SDL.EndGPUCopyPass(copyPass.Handle);

                PendingReadbackSlot = WriteSlotIndex;
                WriteSlotIndex = 1 - WriteSlotIndex;
            }


            float grayIn = environment.Exposure.Key;
            float grayOut = grayIn * environment.ToneMap.MidtoneScale;

            float a = environment.ToneMap.Contrast;
            float d = environment.ToneMap.Shoulder;
            float powMidInA = float.Pow(grayIn, a);
            float powHdrMaxA = float.Pow(environment.ToneMap.MaxLuminance, a);
            float powMidInAD = float.Pow(grayIn, a * d);
            float powHdrMaxAD = float.Pow(environment.ToneMap.MaxLuminance, a * d);

            float denominator = (powHdrMaxAD - powMidInAD) * grayOut;
            if (denominator < 0.00001f && -0.00001f < denominator) denominator = 0.00001f;

            float b = (-powMidInA + powHdrMaxA * grayOut) / denominator;
            float c = (powHdrMaxAD * powMidInA - powHdrMaxA * powMidInAD * grayOut) / denominator;

            PostProcessConstants postProcessConstants = new()
            {
                BloomThreshold = environment.Bloom.Threshold,
                BloomIntensity = environment.Bloom.Intensity,
                BloomScatter = environment.Bloom.Scatter,
                BloomSoftKnee = environment.Bloom.SoftKnee,
                BloomTint = environment.Bloom.Tint.ToLinear(),
                Exposure = Exposure,
                ToneMapA = a,
                ToneMapD = a * d,
                ToneMapB = b,
                ToneMapC = c,
            };


            // 3. Extract
            {
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = buffer.BloomMips[0].Texture.Handle,
                    LoadOp = SDL.GPULoadOp.DontCare,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, ExtractPipeline.Handle);
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = buffer.BloomMips[0].Size.Width,
                    H = buffer.BloomMips[0].Size.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });
                SDL.PushGPUFragmentUniformData(cmd.Handle, ShaderSlots.Constant, (nint)(&postProcessConstants), (uint)sizeof(PostProcessConstants));
                SDL.GPUTextureSamplerBinding inputBinding = new() { Texture = buffer.ResolvedHdrBuffer.Texture.Handle, Sampler = Sampler.Handle };
                SDL.BindGPUFragmentSamplers(renderPass.Handle, ShaderSlots.InputTexture, [inputBinding], 1);
                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }


            // 4. Downsample
            for (int i = 0; i < buffer.BloomMips.Count - 1; i++)
            {
                int next = i + 1;
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = buffer.BloomMips[next].Texture.Handle,
                    LoadOp = SDL.GPULoadOp.DontCare,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, DownsamplePipeline.Handle);
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = buffer.BloomMips[next].Size.Width,
                    H = buffer.BloomMips[next].Size.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });

                BlurConstants blur = new()
                {
                    TexelSize = new Vector2(1f / buffer.BloomMips[i].Size.Width, 1f / buffer.BloomMips[i].Size.Height),
                    BloomScatter = 1,
                    IsFirstPass = i == 0 ? 1u : 0u,
                };
                SDL.PushGPUFragmentUniformData(cmd.Handle, ShaderSlots.Constant, (nint)(&blur), (uint)sizeof(BlurConstants));
                SDL.GPUTextureSamplerBinding inputBinding = new() { Texture = buffer.BloomMips[i].Texture.Handle, Sampler = Sampler.Handle };
                SDL.BindGPUFragmentSamplers(renderPass.Handle, ShaderSlots.InputTexture, [inputBinding], 1);
                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }


            // 5. Upsample
            for (int i = buffer.BloomMips.Count - 1; 0 < i; i--)
            {
                int prev = i - 1;
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = buffer.BloomMips[prev].Texture.Handle,
                    LoadOp = SDL.GPULoadOp.Load,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, UpsamplePipeline.Handle);
                SDL.SetGPUBlendConstants(renderPass.Handle, new SDL.FColor() { R = 0.5f, G = 0.5f, B = 0.5f, A = 1f });
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = buffer.BloomMips[prev].Size.Width,
                    H = buffer.BloomMips[prev].Size.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });

                BlurConstants blur = new()
                {
                    TexelSize = new Vector2(1f / buffer.BloomMips[i].Size.Width, 1f / buffer.BloomMips[i].Size.Height),
                    BloomScatter = postProcessConstants.BloomScatter,
                };
                SDL.PushGPUFragmentUniformData(cmd.Handle, ShaderSlots.Constant, (nint)(&blur), (uint)sizeof(BlurConstants));
                SDL.GPUTextureSamplerBinding inputBinding = new() { Texture = buffer.BloomMips[i].Texture.Handle, Sampler = Sampler.Handle };
                SDL.BindGPUFragmentSamplers(renderPass.Handle, ShaderSlots.InputTexture, [inputBinding], 1);
                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }


            // 6. Composite
            {
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = buffer.LdrBuffer.Texture.Handle,
                    LoadOp = SDL.GPULoadOp.DontCare,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, CompositePipeline.Handle);
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = buffer.Size.Width,
                    H = buffer.Size.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });
                SDL.PushGPUFragmentUniformData(cmd.Handle, ShaderSlots.Constant, (nint)(&postProcessConstants), (uint)sizeof(PostProcessConstants));

                Span<SDL.GPUTextureSamplerBinding> bindings = stackalloc SDL.GPUTextureSamplerBinding[2];
                bindings[(int)ShaderSlots.Composite.Hdr] = new() { Texture = buffer.ResolvedHdrBuffer.Texture.Handle, Sampler = Sampler.Handle };
                bindings[(int)ShaderSlots.Composite.Bloom] = new() { Texture = buffer.BloomMips[0].Texture.Handle, Sampler = Sampler.Handle };
                SDL.BindGPUFragmentSamplers(renderPass.Handle, 0, bindings, 2);

                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }


            // 7. FXAA (Antialiasing)
            nint swapchainTexture = Resources.Context.SwapchainTexture;
            if (swapchainTexture != nint.Zero)
            {
                SizeI swapchainSize = Resources.Context.SwapchainSize;
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = swapchainTexture,
                    LoadOp = SDL.GPULoadOp.DontCare,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
                SDL.BindGPUGraphicsPipeline(renderPass.Handle, FxaaPipeline.Handle);
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = 0,
                    Y = 0,
                    W = swapchainSize.Width,
                    H = swapchainSize.Height,
                    MinDepth = 0,
                    MaxDepth = 1,
                });
                SDL.GPUTextureSamplerBinding inputBinding = new() { Texture = buffer.LdrBuffer.Texture.Handle, Sampler = Sampler.Handle };
                SDL.BindGPUFragmentSamplers(renderPass.Handle, ShaderSlots.InputTexture, [inputBinding], 1);
                SDL.DrawGPUPrimitives(renderPass.Handle, 3, 1, 0, 0);
                SDL.EndGPURenderPass(renderPass.Handle);
            }
        }


        [StructLayout(LayoutKind.Sequential)]
        public struct BlurConstants
        {
            public Vector2 TexelSize;
            public float BloomScatter;
            public uint IsFirstPass;

            public BlurConstants()
            {
            }
        }

        private static class ShaderSlots
        {
            public const uint Constant = 0;
            public const uint InputTexture = 0;

            public static class DeferredLighting
            {
                public const uint Ambient = 0;
                public const uint Directional = 1;
                public const uint RawShadow = 2;
            }

            public static class LuminanceHistogram
            {
                public const uint Hdr = 0;
                public const uint RawShadowDepth = 1;
            }

            public static class Composite
            {
                public const uint Hdr = 0;
                public const uint Bloom = 1;
            }
        }
    }
}
