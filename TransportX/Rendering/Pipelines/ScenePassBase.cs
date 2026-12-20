using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public abstract class ScenePassBase : IViewPass
    {
        protected readonly RenderResourceSet Resources;

        private readonly GPUShader VertexShader;
        private readonly GPUShader FragmentShader;
        private readonly Dictionary<PipelineKey, GPUGraphicsPipeline> PipelineCache = [];

        protected readonly RenderQueue RenderQueue = new();

        private uint MaxAnisotropy;
        protected GPUSampler Sampler { get; private set; }

        protected ScenePassBase(RenderResourceSet resources)
        {
            Resources = resources;
            GPUDevice device = Resources.Context.Device;

            VertexShader = ShaderFactory.CreateGraphicsShader(device, "VS.hlsl", "main", ShaderCross.ShaderStage.Vertex);
            FragmentShader = ShaderFactory.CreateGraphicsShader(device, "PS.hlsl", "main", ShaderCross.ShaderStage.Fragment);

            UpdateSampler(16);
        }

        public virtual void Dispose()
        {
            RenderQueue.Dispose();
            foreach (GPUGraphicsPipeline pipeline in PipelineCache.Values)
            {
                pipeline.Dispose();
            }
            PipelineCache.Clear();
            VertexShader.Dispose();
            FragmentShader.Dispose();
            Sampler.Dispose();
        }

        public abstract void Execute(in ViewPassContext context, WorldBase world);

        protected unsafe void ExecuteDrawPass(in ViewPassContext context, in SceneConstants sceneConstants)
        {
            if (MaxAnisotropy != context.Options.MaxAnisotropy)
            {
                UpdateSampler((uint)context.Options.MaxAnisotropy);
            }

            bool isDeferred = context.OutputMode == RenderPassOutputMode.Deferred;
            PostProcessingBuffer? postProcessingBuffer = Resources.Context.PostProcessingBuffer;
            if (isDeferred && postProcessingBuffer is null)
            {
                RenderQueue.Clear();
                return;
            }

            bool hasDepthTarget = isDeferred || context.Surface.DepthTexture is not null;
            bool reflect = context.Flags.HasFlag(RenderPassFlags.Reflect);
            PipelineKey key = new(isDeferred, context.Surface.ColorFormat, context.Surface.DepthFormat, hasDepthTarget, reflect);
            GPUGraphicsPipeline pipeline = GetOrCreatePipeline(key);

            GPUCommandBuffer commandBuffer = Resources.Context.CommandBuffer;

            RenderQueue.Upload(Resources.Context.Device, commandBuffer, Resources.InstanceBuffer);

            SDL.GPULoadOp colorLoadOperation = context.ColorLoadOperation;
            SDL.GPUDepthStencilTargetInfo depthTarget = default;
            if (hasDepthTarget)
            {
                depthTarget = new SDL.GPUDepthStencilTargetInfo()
                {
                    Texture = context.Surface.DepthTexture!.Handle,
                    ClearDepth = 1.0f,
                    ClearStencil = 0,
                    LoadOp = SDL.GPULoadOp.Clear,
                    StoreOp = SDL.GPUStoreOp.Store,
                    StencilLoadOp = SDL.GPULoadOp.Clear,
                    StencilStoreOp = SDL.GPUStoreOp.DontCare,
                };
            }

            GPURenderPass renderPass;
            if (isDeferred)
            {
                Span<SDL.GPUColorTargetInfo> colorTargets = [
                    new()
                    {
                        Texture = postProcessingBuffer!.AmbientBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 0.5f, G = 0.5f, B = 0.5f, A = 1f },
                        LoadOp = colorLoadOperation,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                    new()
                    {
                        Texture = postProcessingBuffer.DirectionalBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 0f, G = 0f, B = 0f, A = 1f },
                        LoadOp = colorLoadOperation,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                    new()
                    {
                        Texture = postProcessingBuffer.RawShadowDepthBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 1f, G = float.PositiveInfinity, B = 0f, A = 0f },
                        LoadOp = colorLoadOperation,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                ];
                renderPass = new GPURenderPass(SDL.BeginGPURenderPass(commandBuffer.Handle, colorTargets, 3, depthTarget));
            }
            else
            {
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = context.Surface.ColorTexture!.Handle,
                    LayerOrDepthPlane = context.Surface.ColorLayerOrDepthPlane,
                    ClearColor = new SDL.FColor { R = 0.5f, G = 0.5f, B = 0.5f, A = 1f },
                    LoadOp = colorLoadOperation,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                renderPass = hasDepthTarget
                    ? new GPURenderPass(SDL.BeginGPURenderPass(commandBuffer.Handle, [colorTarget], 1, depthTarget))
                    : new GPURenderPass(SDL.BeginGPURenderPass(commandBuffer.Handle, [colorTarget], 1, nint.Zero));
            }

            SDL.BindGPUGraphicsPipeline(renderPass.Handle, pipeline.Handle);
            SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
            {
                X = 0,
                Y = 0,
                W = context.Surface.Size.Width,
                H = context.Surface.Size.Height,
                MinDepth = 0,
                MaxDepth = 1,
            });

            SceneConstants localSceneConstants = sceneConstants;
            CSMSamplingConstants localShadowConstants = Resources.Context.Shadow.Constants;

            SDL.PushGPUVertexUniformData(commandBuffer.Handle, MainShaderSlots.VertexConstants.Scene, (nint)(&localSceneConstants), (uint)sizeof(SceneConstants));
            SDL.PushGPUFragmentUniformData(commandBuffer.Handle, MainShaderSlots.PixelConstants.Scene, (nint)(&localSceneConstants), (uint)sizeof(SceneConstants));
            SDL.PushGPUFragmentUniformData(commandBuffer.Handle, MainShaderSlots.PixelConstants.CSMSampling, (nint)(&localShadowConstants), (uint)sizeof(CSMSamplingConstants));

            RenderContext.IBLBindings iblBindings = Resources.Context.IBL;
            RenderContext.ShadowBindings shadowBindings = Resources.Context.Shadow;
            Span<SDL.GPUTextureSamplerBinding> auxiliaryBindings = [
                new()
                {
                    Texture = iblBindings.EnvironmentTexture?.Handle ?? Resources.DummyCubeTexture.Handle,
                    Sampler = iblBindings.TextureSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = iblBindings.BrdfLutTexture?.Handle ?? Resources.DummyTexture.Handle,
                    Sampler = iblBindings.BrdfSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = shadowBindings.MapTexture?.Handle ?? Resources.DummyTexture.Handle,
                    Sampler = shadowBindings.ComparisonSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = iblBindings.IrradianceTexture?.Handle ?? Resources.DummyCubeTexture.Handle,
                    Sampler = iblBindings.TextureSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
            ];
            SDL.BindGPUFragmentSamplers(renderPass.Handle, MainShaderSlots.PixelTextures.EnvironmentIBL, auxiliaryBindings, 4);
            Resources.LightBuffer.Bind(renderPass, MainShaderSlots.PixelStorageBuffers.Lights);

            RenderQueue.Render(new DrawContext()
            {
                CommandBuffer = commandBuffer,
                RenderPass = renderPass,
                InstanceBuffer = Resources.InstanceBuffer.Buffer,
                MaterialSampler = Sampler,
                DummyTexture = Resources.DummyTexture,
                LightBufferWorkaround = Resources.LightBuffer as D3D12LightBufferWorkaround,
                BindMaterial = true,
            });

            SDL.EndGPURenderPass(renderPass.Handle);
            RenderQueue.Clear();
        }

        private unsafe GPUGraphicsPipeline GetOrCreatePipeline(PipelineKey key)
        {
            if (PipelineCache.TryGetValue(key, out GPUGraphicsPipeline? cached))
            {
                return cached;
            }

            GPUDevice device = Resources.Context.Device;
            ReadOnlySpan<SDL.GPUVertexBufferDescription> vertexBuffers = IRenderer.DefaultVertexBufferDescriptions;
            ReadOnlySpan<SDL.GPUVertexAttribute> vertexAttributes = IRenderer.DefaultVertexAttributes;

            SDL.GPUColorTargetBlendState alphaBlend = new()
            {
                SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.Zero,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                EnableBlend = true,
            };

            Span<SDL.GPUColorTargetDescription> colorTargets = stackalloc SDL.GPUColorTargetDescription[3];
            uint colorTargetCount;
            if (key.IsDeferred)
            {
                colorTargetCount = 3;
                colorTargets[0] = new() { Format = SDL.GPUTextureFormat.R11G11B10UFloat, BlendState = alphaBlend };
                colorTargets[1] = new() { Format = SDL.GPUTextureFormat.R11G11B10UFloat };
                colorTargets[2] = new() { Format = SDL.GPUTextureFormat.R16G16Float };
            }
            else
            {
                colorTargetCount = 1;
                colorTargets[0] = key.HasDepthTarget
                    ? new() { Format = key.ColorFormat, BlendState = alphaBlend }
                    : new() { Format = key.ColorFormat };
            }

            fixed (SDL.GPUVertexBufferDescription* pVertexBuffers = vertexBuffers)
            fixed (SDL.GPUVertexAttribute* pVertexAttributes = vertexAttributes)
            fixed (SDL.GPUColorTargetDescription* pColorTargets = colorTargets)
            {
                SDL.GPUGraphicsPipelineCreateInfo pipelineInfo = new()
                {
                    VertexShader = VertexShader.Handle,
                    FragmentShader = FragmentShader.Handle,
                    VertexInputState = new SDL.GPUVertexInputState()
                    {
                        VertexBufferDescriptions = (nint)pVertexBuffers,
                        NumVertexBuffers = (uint)vertexBuffers.Length,
                        VertexAttributes = (nint)pVertexAttributes,
                        NumVertexAttributes = (uint)vertexAttributes.Length,
                    },
                    PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                    RasterizerState = new SDL.GPURasterizerState()
                    {
                        FillMode = SDL.GPUFillMode.Fill,
                        CullMode = SDL.GPUCullMode.Back,
                        FrontFace = key.Reflect ? SDL.GPUFrontFace.CounterClockwise : SDL.GPUFrontFace.Clockwise,
                        EnableDepthClip = true,
                    },
                    MultisampleState = new SDL.GPUMultisampleState()
                    {
                        SampleCount = SDL.GPUSampleCount.SampleCount1,
                    },
                    DepthStencilState = key.HasDepthTarget
                        ? new SDL.GPUDepthStencilState()
                        {
                            CompareOp = SDL.GPUCompareOp.Less,
                            EnableDepthTest = true,
                            EnableDepthWrite = true,
                            EnableStencilTest = false,
                        }
                        : new SDL.GPUDepthStencilState()
                        {
                            EnableDepthTest = false,
                            EnableDepthWrite = false,
                            EnableStencilTest = false,
                        },
                    TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo()
                    {
                        ColorTargetDescriptions = (nint)pColorTargets,
                        NumColorTargets = colorTargetCount,
                        DepthStencilFormat = key.DepthFormat,
                        HasDepthStencilTarget = key.HasDepthTarget,
                    },
                };

                nint handle = SDL.CreateGPUGraphicsPipeline(device.Handle, pipelineInfo);
                if (handle == nint.Zero)
                {
                    throw new InvalidOperationException($"シーンパスのパイプライン作成に失敗しました: {SDL.GetError()}");
                }

                GPUGraphicsPipeline pipeline = new(device, handle);
                PipelineCache.Add(key, pipeline);
                return pipeline;
            }
        }

        [MemberNotNull(nameof(Sampler))]
        private void UpdateSampler(uint maxAnisotropy)
        {
            Sampler?.Dispose();

            MaxAnisotropy = maxAnisotropy;
            Sampler = new GPUSampler(Resources.Context.Device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.Repeat,
                AddressModeV = SDL.GPUSamplerAddressMode.Repeat,
                AddressModeW = SDL.GPUSamplerAddressMode.Repeat,
                MaxAnisotropy = maxAnisotropy,
                MinLod = 0,
                MaxLod = float.MaxValue,
                EnableAnisotropy = 1 < maxAnisotropy,
            });
        }


        private readonly record struct PipelineKey(
            bool IsDeferred,
            SDL.GPUTextureFormat ColorFormat,
            SDL.GPUTextureFormat DepthFormat,
            bool HasDepthTarget,
            bool Reflect);
    }
}
