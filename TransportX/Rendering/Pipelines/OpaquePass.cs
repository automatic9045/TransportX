using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using TransportX.Mathematics;

using TransportX.Bodies;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class OpaquePass : IRenderPass
    {
        protected readonly RenderResourceSet Resources;

        private readonly GPUShader VertexShader;
        private readonly GPUShader FragmentShader;
        private readonly Dictionary<PipelineKey, GPUGraphicsPipeline> PipelineCache = [];

        protected readonly RenderQueue RenderQueue = new();
        protected readonly LightQueue LightQueue = new();

        private uint MaxAnisotropy;
        protected GPUSampler Sampler { get; private set; }

        public OpaquePass(RenderResourceSet resources)
        {
            Resources = resources;
            GPUDevice device = Resources.Context.Device;

            VertexShader = ShaderFactory.CreateGraphicsShader(device, "VS.hlsl", "main", ShaderCross.ShaderStage.Vertex);
            FragmentShader = ShaderFactory.CreateGraphicsShader(device, "PS.hlsl", "main", ShaderCross.ShaderStage.Fragment);

            UpdateSampler(16);
        }

        public void Dispose()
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
                colorTargets[0] = new() { Format = key.ColorFormat, BlendState = alphaBlend };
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
                    DepthStencilState = new SDL.GPUDepthStencilState()
                    {
                        CompareOp = SDL.GPUCompareOp.Less,
                        EnableDepthTest = true,
                        EnableDepthWrite = true,
                        EnableStencilTest = false,
                    },
                    TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo()
                    {
                        ColorTargetDescriptions = (nint)pColorTargets,
                        NumColorTargets = colorTargetCount,
                        DepthStencilFormat = key.DepthFormat,
                        HasDepthStencilTarget = true,
                    },
                };

                nint handle = SDL.CreateGPUGraphicsPipeline(device.Handle, pipelineInfo);
                if (handle == nint.Zero)
                {
                    throw new InvalidOperationException($"不透明パスのパイプライン作成に失敗しました: {SDL.GetError()}");
                }

                GPUGraphicsPipeline pipeline = new(device, handle);
                PipelineCache.Add(key, pipeline);
                return pipeline;
            }
        }

        public unsafe void Execute(in RenderPassContext context, WorldBase world)
        {
            if (context.ViewportSize.Width == 0 || context.ViewportSize.Height == 0) return;
            if (MaxAnisotropy != context.Options.MaxAnisotropy)
            {
                UpdateSampler((uint)context.Options.MaxAnisotropy);
            }

            bool isDeferred = context.OutputMode == RenderPassOutputMode.Deferred;
            PostProcessingBuffer? postBuffer = Resources.Context.PostProcessingBuffer;
            if (isDeferred && postBuffer is null) return;

            bool reflect = context.Flags.HasFlag(RenderPassFlags.Reflect);
            PipelineKey key = new(isDeferred, context.Surface.ColorFormat, context.Surface.DepthFormat, reflect);
            GPUGraphicsPipeline pipeline = GetOrCreatePipeline(key);

            Matrix4x4 viewProjection = context.ViewContext.View * context.ViewContext.Projection;

            Matrix4x4 cullingViewProjection = viewProjection;
            if (reflect) cullingViewProjection *= Matrix4x4.CreateScale(-1, 1, 1);
            FrustumCullingVolume culler = new(new BoundingFrustum(cullingViewProjection));

            LightQueue.SubmitLights(context.ViewContext, culler, world.Chunks, world.Bodies, context.Options.DrawChunkCount);
            int lightCount = LightQueue.Upload(Resources.Context.Device, Resources.Context.CommandBuffer, Resources.LightBuffer);
            LightQueue.Clear();

            SceneConstants sceneConstants = new()
            {
                ViewProjection = Matrix4x4.Transpose(viewProjection),
                CameraPosition = context.ViewContext.WorldPose.Pose.Position,
                LightCount = (uint)lightCount,
                LightColor = world.DirectionalLight.Color.Linear,
                IBLIntensity = world.DefaultEnvironment.IBL.Intensity,
                LightDirection = world.DirectionalLight.Direction,
                LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                PassFlags = (uint)context.Flags,
                OutputMode = (uint)context.OutputMode,
                ViewportSizeInverse = new Vector2(1f / context.ViewportSize.Width, 1f / context.ViewportSize.Height),
                IBLSaturation = world.DefaultEnvironment.IBL.Saturation,
            };
            SceneConstants backgroundSceneConstants = sceneConstants with
            {
                LightCount = 0,
                PassFlags = (uint)(context.Flags | RenderPassFlags.DisableShadows | RenderPassFlags.InfiniteDepth),
            };

            // 1. Background pass (Clear color + Clear depth)
            RenderQueue.SubmitBackground(Resources.Context.Device, context.ViewContext, world.BackgroundModels, context.Purpose);
            ExecutePass(context, pipeline, postBuffer, isDeferred, clearColor: true, backgroundSceneConstants);

            // 2. Main scene pass (Load color + Clear depth)
            RenderQueue.SubmitChunks(Resources.Context.Device, context.ViewContext, culler, world.Chunks, RenderLayer.Normal, context.Purpose, context.Options.DrawChunkCount);
            RenderQueue.SubmitBodies(Resources.Context.Device, context.ViewContext, culler, world.Bodies, RenderLayer.Normal, context.Purpose, context.Options.DrawChunkCount);
            ExecutePass(context, pipeline, postBuffer, isDeferred, clearColor: false, sceneConstants);
        }

        private unsafe void ExecutePass(
            in RenderPassContext context,
            GPUGraphicsPipeline pipeline,
            PostProcessingBuffer? postBuffer,
            bool isDeferred,
            bool clearColor,
            in SceneConstants sceneConstants)
        {
            GPUCommandBuffer cmd = Resources.Context.CommandBuffer;

            RenderQueue.Upload(Resources.Context.Device, cmd, Resources.InstanceBuffer);

            SDL.GPULoadOp colorLoadOp = clearColor ? SDL.GPULoadOp.Clear : SDL.GPULoadOp.Load;
            SDL.GPUDepthStencilTargetInfo depthTarget = new()
            {
                Texture = context.Surface.DepthTexture!.Handle,
                ClearDepth = 1.0f,
                ClearStencil = 0,
                LoadOp = SDL.GPULoadOp.Clear,
                StoreOp = SDL.GPUStoreOp.Store,
                StencilLoadOp = SDL.GPULoadOp.Clear,
                StencilStoreOp = SDL.GPUStoreOp.DontCare,
            };

            GPURenderPass renderPass;
            if (isDeferred)
            {
                Span<SDL.GPUColorTargetInfo> colorTargets = [
                    new()
                    {
                        Texture = postBuffer!.AmbientBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 0.5f, G = 0.5f, B = 0.5f, A = 1f },
                        LoadOp = colorLoadOp,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                    new()
                    {
                        Texture = postBuffer.DirectionalBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 0f, G = 0f, B = 0f, A = 1f },
                        LoadOp = colorLoadOp,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                    new()
                    {
                        Texture = postBuffer.RawShadowDepthBuffer.Texture.Handle,
                        ClearColor = new SDL.FColor { R = 1f, G = float.PositiveInfinity, B = 0f, A = 0f },
                        LoadOp = colorLoadOp,
                        StoreOp = SDL.GPUStoreOp.Store,
                    },
                ];
                renderPass = new GPURenderPass(SDL.BeginGPURenderPass(cmd.Handle, colorTargets, 3, depthTarget));
            }
            else
            {
                SDL.GPUColorTargetInfo colorTarget = new()
                {
                    Texture = context.Surface.ColorTexture!.Handle,
                    ClearColor = new SDL.FColor { R = 0.5f, G = 0.5f, B = 0.5f, A = 1f },
                    LoadOp = colorLoadOp,
                    StoreOp = SDL.GPUStoreOp.Store,
                };
                renderPass = new GPURenderPass(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, depthTarget));
            }

            SDL.BindGPUGraphicsPipeline(renderPass.Handle, pipeline.Handle);
            SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
            {
                X = 0,
                Y = 0,
                W = context.ViewportSize.Width,
                H = context.ViewportSize.Height,
                MinDepth = 0,
                MaxDepth = 1,
            });

            SceneConstants localScene = sceneConstants;
            CSMSamplingConstants localCsm = Resources.Context.Shadow.Constants;

            SDL.PushGPUVertexUniformData(cmd.Handle, MainShaderSlots.VertexConstants.Scene, (nint)(&localScene), (uint)sizeof(SceneConstants));
            SDL.PushGPUFragmentUniformData(cmd.Handle, MainShaderSlots.PixelConstants.Scene, (nint)(&localScene), (uint)sizeof(SceneConstants));
            SDL.PushGPUFragmentUniformData(cmd.Handle, MainShaderSlots.PixelConstants.CSMSampling, (nint)(&localCsm), (uint)sizeof(CSMSamplingConstants));

            RenderContext.IBLBindings ibl = Resources.Context.IBL;
            RenderContext.ShadowBindings shadow = Resources.Context.Shadow;
            Span<SDL.GPUTextureSamplerBinding> auxBindings = [
                new()
                {
                    Texture = ibl.EnvironmentTexture?.Handle ?? Resources.DummyCubeTexture.Handle,
                    Sampler = ibl.TextureSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = ibl.BrdfLutTexture?.Handle ?? Resources.DummyTexture.Handle,
                    Sampler = ibl.BrdfSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = shadow.MapTexture?.Handle ?? Resources.DummyTexture.Handle,
                    Sampler = shadow.ComparisonSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
                new()
                {
                    Texture = ibl.IrradianceTexture?.Handle ?? Resources.DummyCubeTexture.Handle,
                    Sampler = ibl.TextureSampler?.Handle ?? Resources.LinearClampSampler.Handle,
                },
            ];
            SDL.BindGPUFragmentSamplers(renderPass.Handle, MainShaderSlots.PixelTextures.EnvironmentIBL, auxBindings, 4);
            Resources.LightBuffer.Bind(renderPass, MainShaderSlots.PixelStorageBuffers.Lights);

            RenderQueue.Render(new DrawContext()
            {
                CommandBuffer = cmd,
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
            bool Reflect);
    }
}
