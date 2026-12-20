using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using TransportX.Mathematics;

using TransportX.Cameras;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class DebugPass : IFramePass
    {
        private static readonly RenderLayer[] DebugLayers = [.. Enum.GetValues<RenderLayer>().Where(layer => layer != RenderLayer.Normal)];


        protected readonly RenderResourceSet Resources;
        protected readonly GPUGraphicsPipeline Pipeline;
        protected readonly RenderQueue RenderQueue = new();

        public unsafe DebugPass(RenderResourceSet resources)
        {
            Resources = resources;
            GPUDevice device = Resources.Context.Device;

            using GPUShader vertexShader = ShaderFactory.CreateGraphicsShader(device, "VS.hlsl", "main", ShaderCross.ShaderStage.Vertex);
            using GPUShader fragmentShader = ShaderFactory.CreateGraphicsShader(device, "DebugPS.hlsl", "main", ShaderCross.ShaderStage.Fragment);

            ReadOnlySpan<SDL.GPUVertexBufferDescription> vertexBuffers = IRenderer.DefaultVertexBufferDescriptions;
            ReadOnlySpan<SDL.GPUVertexAttribute> vertexAttributes = IRenderer.DefaultVertexAttributes;

            SDL.GPUColorTargetDescription colorTargetDesc = new()
            {
                Format = Resources.Context.SwapchainFormat,
                BlendState = new SDL.GPUColorTargetBlendState()
                {
                    SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                    DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                    ColorBlendOp = SDL.GPUBlendOp.Add,
                    SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                    DstAlphaBlendFactor = SDL.GPUBlendFactor.Zero,
                    AlphaBlendOp = SDL.GPUBlendOp.Add,
                    EnableBlend = true,
                },
            };

            fixed (SDL.GPUVertexBufferDescription* pVertexBuffers = vertexBuffers)
            fixed (SDL.GPUVertexAttribute* pVertexAttributes = vertexAttributes)
            {
                SDL.GPUGraphicsPipelineCreateInfo pipelineInfo = new()
                {
                    VertexShader = vertexShader.Handle,
                    FragmentShader = fragmentShader.Handle,
                    VertexInputState = new SDL.GPUVertexInputState()
                    {
                        VertexBufferDescriptions = (nint)pVertexBuffers,
                        NumVertexBuffers = (uint)vertexBuffers.Length,
                        VertexAttributes = (nint)pVertexAttributes,
                        NumVertexAttributes = (uint)vertexAttributes.Length,
                    },
                    PrimitiveType = SDL.GPUPrimitiveType.LineList,
                    RasterizerState = new SDL.GPURasterizerState()
                    {
                        FillMode = SDL.GPUFillMode.Line,
                        CullMode = SDL.GPUCullMode.None,
                        FrontFace = SDL.GPUFrontFace.Clockwise,
                        EnableDepthClip = true,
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

                nint pipelineHandle = SDL.CreateGPUGraphicsPipeline(device.Handle, pipelineInfo);
                if (pipelineHandle == nint.Zero)
                {
                    throw new InvalidOperationException($"デバッグパイプラインの作成に失敗しました: {SDL.GetError()}");
                }
                Pipeline = new GPUGraphicsPipeline(device, pipelineHandle);
            }
        }

        public void Dispose()
        {
            RenderQueue.Dispose();
            Pipeline.Dispose();
        }

        public unsafe void Execute(in FramePassContext context, WorldBase world)
        {
            if (context.Surface.Size.Width == 0 || context.Surface.Size.Height == 0) return;

            Matrix4x4 viewProjection = context.ViewContext.View * context.ViewContext.Projection;
            FrustumCullingVolume culler = new(new BoundingFrustum(viewProjection));

            bool anyLayerVisible = false;
            foreach (RenderLayer layer in DebugLayers)
            {
                switch (layer)
                {
                    case RenderLayer.Colliders:
                        if (!context.Camera.VisibleLayers.HasFlag(ICamera.VisualLayers.Colliders)) continue;
                        break;

                    case RenderLayer.Network:
                        if (!context.Camera.VisibleLayers.HasFlag(ICamera.VisualLayers.Network)) continue;
                        break;

                    case RenderLayer.Traffic:
                        if (!context.Camera.VisibleLayers.HasFlag(ICamera.VisualLayers.Traffic)) continue;
                        break;
                }

                anyLayerVisible = true;
                RenderQueue.SubmitChunks(Resources.Context.Device, context.ViewContext, culler, world.Chunks, layer, RenderPassPurpose.Debug, context.Options.DrawChunkCount);
                RenderQueue.SubmitBodies(Resources.Context.Device, context.ViewContext, culler, world.Bodies, layer, RenderPassPurpose.Debug, context.Options.DrawChunkCount);
            }

            if (!anyLayerVisible) return;

            GPUSwapchainTexture swapchainTexture = Resources.Context.SwapchainTexture;
            if (swapchainTexture.IsNull)
            {
                RenderQueue.Clear();
                return;
            }

            Size swapchainSize = Resources.Context.SwapchainSize;
            GPUCommandBuffer cmd = Resources.Context.CommandBuffer;

            RenderQueue.Upload(Resources.Context.Device, cmd, Resources.InstanceBuffer);

            SDL.GPUColorTargetInfo colorTarget = new()
            {
                Texture = swapchainTexture.Handle,
                LoadOp = SDL.GPULoadOp.Load,
                StoreOp = SDL.GPUStoreOp.Store,
            };
            GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [colorTarget], 1, nint.Zero));
            SDL.BindGPUGraphicsPipeline(renderPass.Handle, Pipeline.Handle);
            SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
            {
                X = 0,
                Y = 0,
                W = swapchainSize.Width,
                H = swapchainSize.Height,
                MinDepth = 0,
                MaxDepth = 1,
            });

            SceneConstants sceneConstants = new()
            {
                ViewProjection = Matrix4x4.Transpose(viewProjection),
                CameraPosition = context.ViewContext.WorldPose.Pose.Position,
                LightColor = world.DirectionalLight.Color.Linear,
                LightDirection = world.DirectionalLight.Direction,
                LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                PassFlags = (uint)RenderPassFlags.None,
                OutputMode = (uint)RenderPassOutputMode.Forward,
                ViewportSizeInverse = new Vector2(1f / context.Surface.Size.Width, 1f / context.Surface.Size.Height),
            };
            SDL.PushGPUVertexUniformData(cmd.Handle, MainShaderSlots.VertexConstants.Scene, (nint)(&sceneConstants), (uint)sizeof(SceneConstants));

            RenderQueue.Render(new DrawContext()
            {
                CommandBuffer = cmd,
                RenderPass = renderPass,
                InstanceBuffer = Resources.InstanceBuffer.Buffer,
                BindMaterial = true,
            });

            SDL.EndGPURenderPass(renderPass.Handle);
            RenderQueue.Clear();
        }
    }
}
