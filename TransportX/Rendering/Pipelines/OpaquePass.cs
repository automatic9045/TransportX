using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class OpaquePass : IRenderPass
    {
        protected readonly RenderResourceSet Resources;

        protected readonly GraphicsPipelineState PipelineState;
        protected readonly GraphicsPipelineState ReflectPipelineState;

        protected readonly RenderQueue RenderQueue = new();

        private SamplerDescription SamplerDesc;
        protected ID3D11SamplerState SamplerState { get; private set; }

        public OpaquePass(RenderResourceSet resources)
        {
            Resources = resources;


            using Blob vsBlob = ShaderFactory.CompileFromResource("VS.hlsl", "main", "VS", "vs_5_0");
            ID3D11VertexShader vertexShader = Resources.Context.DeviceContext.Device.CreateVertexShader(vsBlob);

            using Blob psBlob = ShaderFactory.CompileFromResource("PS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader pixelShader = Resources.Context.DeviceContext.Device.CreatePixelShader(psBlob);

            ID3D11InputLayout inputLayout = Resources.Context.DeviceContext.Device.CreateInputLayout(IRenderer.DefaultInputElements.ToArray(), vsBlob);

            RasterizerDescription rasterizerDesc = new()
            {
                AntialiasedLineEnable = false,
                CullMode = CullMode.Back,
                DepthBias = 0,
                DepthBiasClamp = 0,
                DepthClipEnable = true,
                FillMode = FillMode.Solid,
                FrontCounterClockwise = false,
                MultisampleEnable = false,
                ScissorEnable = false,
                SlopeScaledDepthBias = 0,
            };
            ID3D11RasterizerState rasterizerState = Resources.Context.DeviceContext.Device.CreateRasterizerState(rasterizerDesc);

            rasterizerDesc.FrontCounterClockwise = true;
            ID3D11RasterizerState reflectRasterizerState = Resources.Context.DeviceContext.Device.CreateRasterizerState(rasterizerDesc);

            BlendDescription blendDesc = new()
            {
                AlphaToCoverageEnable = true,
                IndependentBlendEnable = true,
            };
            blendDesc.RenderTarget[0] = new RenderTargetBlendDescription()
            {
                BlendEnable = true,
                SourceBlend = Blend.SourceAlpha,
                DestinationBlend = Blend.InverseSourceAlpha,
                BlendOperation = BlendOperation.Add,
                SourceBlendAlpha = Blend.One,
                DestinationBlendAlpha = Blend.Zero,
                BlendOperationAlpha = BlendOperation.Add,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            blendDesc.RenderTarget[1] = new RenderTargetBlendDescription()
            {
                BlendEnable = false,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            blendDesc.RenderTarget[2] = new RenderTargetBlendDescription()
            {
                BlendEnable = false,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            blendDesc.RenderTarget[3] = new RenderTargetBlendDescription()
            {
                BlendEnable = false,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            ID3D11BlendState blendState = Resources.Context.DeviceContext.Device.CreateBlendState(blendDesc);

            PipelineState = new GraphicsPipelineState()
            {
                VertexShader = vertexShader,
                PixelShader = pixelShader,
                InputLayout = inputLayout,
                RasterizerState = rasterizerState,
                BlendState = blendState,
                DepthStencilState = null,
                PrimitiveTopology = PrimitiveTopology.TriangleList,
            };
            ReflectPipelineState = PipelineState with
            {
                RasterizerState = reflectRasterizerState,
            };

            UpdateSamplerState(16);
        }

        public void Dispose()
        {
            RenderQueue.Dispose();
            ReflectPipelineState.RasterizerState?.Dispose();
            PipelineState.Dispose();
            SamplerState.Dispose();
        }

        public void Execute(in RenderPassContext context, WorldBase world)
        {
            if (context.ViewportSize.Width == 0 || context.ViewportSize.Height == 0) return;
            if (SamplerDesc.MaxAnisotropy != context.Options.MaxAnisotropy)
            {
                UpdateSamplerState((uint)context.Options.MaxAnisotropy);
            }

            Resources.Context.DeviceContext.RSSetViewport(0, 0, context.ViewportSize.Width, context.ViewportSize.Height);
            Resources.Context.DeviceContext.PSSetSamplers(MainShaderSlots.PixelTextures.BaseColor, MainShaderSlots.PixelTextures.MaterialCount,
                [SamplerState, SamplerState, SamplerState, SamplerState]);

            Resources.Context.DeviceContext.VSSetConstantBuffer(MainShaderSlots.VertexConstants.Scene, Resources.SceneBuffer);

            Resources.Context.DeviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Material, Resources.MaterialBuffer);
            Resources.Context.DeviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Environment, Resources.EnvironmentBuffer);
            Resources.Context.DeviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Scene, Resources.SceneBuffer);

            Matrix4x4 viewProjection = context.ViewContext.View * context.ViewContext.Projection;

            SceneConstants sceneConstants = new()
            {
                ViewProjection = Matrix4x4.Transpose(viewProjection),
                CameraPosition = context.ViewContext.WorldPose.Pose.Position,
                LightColor = world.DirectionalLight.Color.ToLinear(),
                LightDirection = world.DirectionalLight.Direction,
                LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                PassFlags = (uint)context.Flags,
                OutputMode = (uint)context.OutputMode,
                ViewportSizeInverse = new Vector2(1f / context.ViewportSize.Width, 1f / context.ViewportSize.Height),
            };
            SceneConstants backgroundSceneConstants = sceneConstants with
            {
                PassFlags = (uint)(context.Flags | RenderPassFlags.DisableShadows | RenderPassFlags.InfiniteDepth),
            };
            Resources.Context.DeviceContext.UpdateSubresource(backgroundSceneConstants, Resources.SceneBuffer);

            EnvironmentConstants environmentConstants = new()
            {
                IBLIntensity = world.DefaultEnvironment.IBL.Intensity,
                IBLSaturation = world.DefaultEnvironment.IBL.Saturation,
            };
            Resources.Context.DeviceContext.UpdateSubresource(environmentConstants, Resources.EnvironmentBuffer);

            Resources.Context.ApplyState(context.Flags.HasFlag(RenderPassFlags.Reflect) ? ReflectPipelineState : PipelineState);

            RenderBackground(context, world);
            Resources.Context.DeviceContext.ClearDepthStencilView(context.Surface.DepthStencil, DepthStencilClearFlags.Depth | DepthStencilClearFlags.Stencil, 1, 0);
            Resources.Context.DeviceContext.UpdateSubresource(sceneConstants, Resources.SceneBuffer);
            RenderScene(context, world, viewProjection);
        }

        private void RenderBackground(in RenderPassContext context, WorldBase world)
        {
            RenderQueue.SubmitBackground(Resources.Context.DeviceContext, context.ViewContext, world.BackgroundModels, context.Purpose);
            Flush();
        }

        private void RenderScene(in RenderPassContext context, WorldBase world, in Matrix4x4 viewProjection)
        {
            Matrix4x4 cullingViewProjection = viewProjection;
            if (context.Flags.HasFlag(RenderPassFlags.Reflect)) cullingViewProjection *= Matrix4x4.CreateScale(-1, 1, 1);
            FrustumCullingVolume culler = new(new BoundingFrustum(cullingViewProjection));

            RenderQueue.SubmitChunks(Resources.Context.DeviceContext, context.ViewContext, culler, world.Chunks, RenderLayer.Normal, context.Purpose, context.Options.DrawChunkCount);
            RenderQueue.SubmitBodies(Resources.Context.DeviceContext, context.ViewContext, culler, world.Bodies, RenderLayer.Normal, context.Purpose);
            Flush();
        }

        private void Flush()
        {
            RenderQueue.Render(new DrawContext()
            {
                DeviceContext = Resources.Context.DeviceContext,
                InstanceBuffer = Resources.InstanceBuffer,
                MaterialBuffer = Resources.MaterialBuffer,
            });
            RenderQueue.Clear();
        }

        [MemberNotNull(nameof(SamplerDesc), nameof(SamplerState))]
        private void UpdateSamplerState(uint maxAnisotropy)
        {
            SamplerState?.Dispose();

            SamplerDesc = new()
            {
                Filter = Filter.Anisotropic,
                MaxAnisotropy = maxAnisotropy,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                ComparisonFunc = ComparisonFunction.Never,
                MinLOD = 0,
                MaxLOD = float.MaxValue,
            };
            SamplerState = Resources.Context.DeviceContext.Device.CreateSamplerState(SamplerDesc);
        }
    }
}
