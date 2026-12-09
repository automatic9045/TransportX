using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Importing;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class IBLPass : IRenderPass
    {
        private const int EnvironmentResolution = 128;
        private const int IrradianceResolution = 32;
        private const int PrefilterMipLevels = 5;


        protected readonly RenderResourceSet Resources;

        protected readonly GraphicsPipelineState PipelineState;
        protected readonly ID3D11SamplerState TextureSamplerState;
        protected readonly ID3D11SamplerState BrdfSamplerState;
        protected readonly RenderTextureArray CubeTexture;
        protected readonly ID3D11ShaderResourceView BrdfLutTexture;

        private readonly ID3D11ComputeShader IrradianceShader;
        private readonly ID3D11ComputeShader PrefilterEnvShader;
        private readonly ID3D11Buffer PrefilterBuffer;

        private readonly ID3D11Texture2D IrradianceTexture;
        private readonly ID3D11ShaderResourceView IrradianceSRV;
        private readonly ID3D11UnorderedAccessView IrradianceUAV;

        private readonly ID3D11Texture2D PrefilteredTexture;
        private readonly ID3D11ShaderResourceView PrefilteredSRV;
        private readonly ID3D11UnorderedAccessView[] PrefilteredUAVs;

        protected readonly RenderQueue RenderQueue = new();

        public bool IsGenerated { get; private set; } = false;

        public IBLPass(RenderResourceSet resources)
        {
            Resources = resources;
            ID3D11Device device = Resources.Context.DeviceContext.Device;


            using Blob vsBlob = ShaderFactory.CompileFromResource("VS.hlsl", "main", "VS", "vs_5_0");
            ID3D11VertexShader vertexShader = device.CreateVertexShader(vsBlob);

            using Blob psBlob = ShaderFactory.CompileFromResource("PS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader pixelShader = device.CreatePixelShader(psBlob);

            ID3D11InputLayout inputLayout = device.CreateInputLayout(IRenderer.DefaultInputElements.ToArray(), vsBlob);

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
            ID3D11RasterizerState rasterizerState = device.CreateRasterizerState(rasterizerDesc);

            PipelineState = new GraphicsPipelineState()
            {
                VertexShader = vertexShader,
                PixelShader = pixelShader,
                InputLayout = inputLayout,
                RasterizerState = rasterizerState,
                BlendState = null,
                DepthStencilState = null,
                PrimitiveTopology = PrimitiveTopology.TriangleList
            };

            using Blob irradianceCSBlob = ShaderFactory.CompileFromResource("IBL.IrradianceCS.hlsl", "main", "CS", "cs_5_0");
            IrradianceShader = device.CreateComputeShader(irradianceCSBlob);

            using Blob prefilterEnvCSBlob = ShaderFactory.CompileFromResource("IBL.PrefilterEnvCS.hlsl", "main", "CS", "cs_5_0");
            PrefilterEnvShader = device.CreateComputeShader(prefilterEnvCSBlob);

            BufferDescription prefilterBufferDesc = new()
            {
                Usage = ResourceUsage.Default,
                ByteWidth = (uint)PrefilterConstants.Size,
                BindFlags = BindFlags.ConstantBuffer,
                CPUAccessFlags = CpuAccessFlags.None,
            };
            PrefilterBuffer = device.CreateBuffer(prefilterBufferDesc);


            SamplerDescription textureSamplerDesc = new()
            {
                Filter = Filter.Anisotropic,
                MaxAnisotropy = 16,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                ComparisonFunc = ComparisonFunction.Never,
                MinLOD = 0,
                MaxLOD = float.MaxValue,
            };
            TextureSamplerState = device.CreateSamplerState(textureSamplerDesc);

            SamplerDescription brdfSamplerDesc = new()
            {
                Filter = Filter.MinMagMipLinear,
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp,
                ComparisonFunc = ComparisonFunction.Never,
                MinLOD = 0,
                MaxLOD = float.MaxValue,
            };
            BrdfSamplerState = device.CreateSamplerState(brdfSamplerDesc);

            Texture2DDescription cubeTextureDesc = new()
            {
                Width = EnvironmentResolution,
                Height = EnvironmentResolution,
                MipLevels = 0,
                ArraySize = 6,
                Format = Format.R16G16B16A16_Float,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.TextureCube | ResourceOptionFlags.GenerateMips,
            };
            CubeTexture = new RenderTextureArray(device, cubeTextureDesc, 6);

            Texture2DDescription irradianceDesc = new()
            {
                Width = IrradianceResolution,
                Height = IrradianceResolution,
                MipLevels = 1,
                ArraySize = 6,
                Format = Format.R16G16B16A16_Float,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ShaderResource | BindFlags.UnorderedAccess,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.TextureCube,
            };
            IrradianceTexture = device.CreateTexture2D(irradianceDesc);
            IrradianceSRV = device.CreateShaderResourceView(IrradianceTexture, new ShaderResourceViewDescription()
            {
                Format = irradianceDesc.Format,
                ViewDimension = ShaderResourceViewDimension.TextureCube,
                TextureCube = new TextureCubeShaderResourceView()
                {
                    MipLevels = 1,
                    MostDetailedMip = 0,
                },
            });
            IrradianceUAV = device.CreateUnorderedAccessView(IrradianceTexture, new UnorderedAccessViewDescription()
            {
                Format = irradianceDesc.Format,
                ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
                Texture2DArray = new Texture2DArrayUnorderedAccessView()
                {
                    MipSlice = 0,
                    FirstArraySlice = 0,
                    ArraySize = 6,
                },
            });

            Texture2DDescription prefilteredDesc = new()
            {
                Width = EnvironmentResolution,
                Height = EnvironmentResolution,
                MipLevels = PrefilterMipLevels,
                ArraySize = 6,
                Format = Format.R16G16B16A16_Float,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ShaderResource | BindFlags.UnorderedAccess,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.TextureCube,
            };
            PrefilteredTexture = device.CreateTexture2D(prefilteredDesc);
            PrefilteredSRV = device.CreateShaderResourceView(PrefilteredTexture, new ShaderResourceViewDescription()
            {
                Format = prefilteredDesc.Format,
                ViewDimension = ShaderResourceViewDimension.TextureCube,
                TextureCube = new TextureCubeShaderResourceView()
                {
                    MipLevels = PrefilterMipLevels,
                    MostDetailedMip = 0,
                },
            });
            PrefilteredUAVs = new ID3D11UnorderedAccessView[PrefilterMipLevels];
            for (int mip = 0; mip < PrefilterMipLevels; mip++)
            {
                PrefilteredUAVs[mip] = device.CreateUnorderedAccessView(PrefilteredTexture, new UnorderedAccessViewDescription()
                {
                    Format = prefilteredDesc.Format,
                    ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
                    Texture2DArray = new Texture2DArrayUnorderedAccessView()
                    {
                        MipSlice = (uint)mip,
                        FirstArraySlice = 0,
                        ArraySize = 6,
                    },
                });
            }

            using Stream brdfLutStream = ShaderFactory.GetShaderStream("Brdf.dds")!;
            byte[] brdfLutData = new byte[brdfLutStream.Length];
            brdfLutStream.ReadExactly(brdfLutData);
            BrdfLutTexture = new DDSTextureFactory(device).CreateFromMemory(brdfLutData);
        }

        public void Dispose()
        {
            RenderQueue.Dispose();
            PipelineState.Dispose();
            TextureSamplerState.Dispose();
            BrdfSamplerState.Dispose();
            CubeTexture.Dispose();
            BrdfLutTexture.Dispose();

            IrradianceShader.Dispose();
            PrefilterEnvShader.Dispose();
            PrefilterBuffer.Dispose();

            IrradianceUAV.Dispose();
            IrradianceSRV.Dispose();
            IrradianceTexture.Dispose();

            for (int i = 0; i < PrefilteredUAVs.Length; i++) PrefilteredUAVs[i].Dispose();
            PrefilteredSRV.Dispose();
            PrefilteredTexture.Dispose();
        }

        public void Invalidate()
        {
            IsGenerated = false;
        }

        public void Execute(in RenderPassContext context, WorldBase world)
        {
            if (!IsGenerated)
            {
                Generate(world, context.Camera.WorldPose, context.ViewportSize);
            }
            Bind();
        }

        private void Generate(WorldBase world, WorldPose cameraWorldPose, SizeI viewportSize)
        {
            ID3D11DeviceContext deviceContext = Resources.Context.DeviceContext;

            Viewport originalViewport = deviceContext.RSGetViewport();
            deviceContext.RSSetViewport(0, 0, EnvironmentResolution, EnvironmentResolution);
            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.EnvironmentIBL, TextureSamplerState);
            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.BrdfLut, BrdfSamplerState);
            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.IrradianceIBL, TextureSamplerState);
            deviceContext.PSSetShaderResource(MainShaderSlots.PixelTextures.EnvironmentIBL, null!);
            deviceContext.PSSetShaderResource(MainShaderSlots.PixelTextures.IrradianceIBL, null!);

            Resources.Context.ApplyState(PipelineState);

            EnvironmentConstants envConstants = new()
            {
                IBLIntensity = 0,
                IBLSaturation = world.DefaultEnvironment.IBL.Saturation,
            };
            deviceContext.UpdateSubresource(envConstants, Resources.EnvironmentBuffer);

            deviceContext.VSSetConstantBuffer(MainShaderSlots.VertexConstants.Scene, Resources.SceneBuffer);
            deviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Material, Resources.MaterialBuffer);
            deviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Environment, Resources.EnvironmentBuffer);
            deviceContext.PSSetConstantBuffer(MainShaderSlots.PixelConstants.Scene, Resources.SceneBuffer);
            deviceContext.PSSetSamplers(MainShaderSlots.PixelTextures.BaseColor, MainShaderSlots.PixelTextures.MaterialCount,
                [TextureSamplerState, TextureSamplerState, TextureSamplerState, TextureSamplerState]);

            Vector3 cameraPosition = cameraWorldPose.Pose.Position;
            Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(float.Pi / 2, 1, 0.1f, 1000);

            ReadOnlySpan<Vector3> targets = [
                cameraPosition + Vector3.UnitX,
                cameraPosition - Vector3.UnitX,
                cameraPosition + Vector3.UnitY,
                cameraPosition - Vector3.UnitY,
                cameraPosition + Vector3.UnitZ,
                cameraPosition - Vector3.UnitZ,
            ];

            ReadOnlySpan<Vector3> ups = [
                Vector3.UnitY,
                Vector3.UnitY,
                -Vector3.UnitZ,
                Vector3.UnitZ,
                Vector3.UnitY,
                Vector3.UnitY,
            ];

            for (int i = 0; i < 6; i++)
            {
                deviceContext.OMSetRenderTargets(CubeTexture.RenderTargetViews[i]);
                deviceContext.ClearRenderTargetView(CubeTexture.RenderTargetViews[i], Colors.Gray);

                Matrix4x4 view = Matrix4x4.CreateLookAtLeftHanded(cameraPosition, targets[i], ups[i]);

                SceneConstants sceneConstants = new()
                {
                    ViewProjection = Matrix4x4.Transpose(view * projection),
                    CameraPosition = cameraPosition,
                    LightColor = world.DirectionalLight.Color.ToLinear(),
                    LightDirection = world.DirectionalLight.Direction,
                    LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                    PassFlags = (uint)RenderPassFlags.DisableShadows,
                    OutputMode = (uint)RenderPassOutputMode.Forward,
                    ViewportSizeInverse = new Vector2(1 / float.Max(1, viewportSize.Width), 1 / float.Max(1, viewportSize.Height)),
                };
                deviceContext.UpdateSubresource(sceneConstants, Resources.SceneBuffer);

                ViewContext viewContext = new()
                {
                    View = view,
                    Projection = projection,
                    WorldPose = cameraWorldPose,
                };

                TransformedDrawContext drawContext = new()
                {
                    DeviceContext = deviceContext,
                    RenderQueue = RenderQueue,
                    ChunkOffset = ChunkIndex.Zero,
                    ViewContext = viewContext,
                    Layer = RenderLayer.Normal,
                    Purpose = RenderPassPurpose.IBL,
                };

                foreach (TransformedModel model in world.BackgroundModels)
                {
                    model.Pose = new Pose(cameraPosition);
                    model.Draw(drawContext);
                }

                RenderQueue.Render(new DrawContext()
                {
                    DeviceContext = deviceContext,
                    InstanceBuffer = Resources.InstanceBuffer,
                    MaterialBuffer = Resources.MaterialBuffer,
                });

                RenderQueue.Clear();
            }

            deviceContext.OMSetRenderTargets((ID3D11RenderTargetView)null!, null);
            deviceContext.GenerateMips(CubeTexture.ShaderResourceView);

            // Diffuse Irradiance CubeMap
            deviceContext.CSSetShader(IrradianceShader);
            deviceContext.CSSetShaderResource(ShaderSlots.EnvironmentTexture, CubeTexture.ShaderResourceView);
            deviceContext.CSSetSampler(ShaderSlots.Sampler, BrdfSamplerState);
            deviceContext.CSSetUnorderedAccessView(ShaderSlots.Output, IrradianceUAV);
            deviceContext.Dispatch(IrradianceResolution / 8, IrradianceResolution / 8, 6);

            // Specular Prefiltered CubeMap
            deviceContext.CSSetShader(PrefilterEnvShader);
            deviceContext.CSSetConstantBuffer(ShaderSlots.PrefilterConstants, PrefilterBuffer);
            for (int mip = 0; mip < PrefilterMipLevels; mip++)
            {
                uint mipSize = (uint)(EnvironmentResolution >> mip);
                PrefilterConstants prefilterConstants = new()
                {
                    Roughness = (float)mip / (PrefilterMipLevels - 1),
                    SourceResolution = EnvironmentResolution,
                };
                deviceContext.UpdateSubresource(prefilterConstants, PrefilterBuffer);
                deviceContext.CSSetUnorderedAccessView(ShaderSlots.Output, PrefilteredUAVs[mip]);

                uint groups = (mipSize + 7) / 8;
                deviceContext.Dispatch(groups, groups, 6);
            }

            deviceContext.CSSetUnorderedAccessView(ShaderSlots.Output, null!);
            deviceContext.CSSetShaderResource(ShaderSlots.EnvironmentTexture, null!);
            deviceContext.CSSetConstantBuffer(ShaderSlots.PrefilterConstants, null!);
            deviceContext.CSSetShader(null!);

            IsGenerated = true;
            deviceContext.RSSetViewport(originalViewport);
        }

        private void Bind()
        {
            ID3D11DeviceContext deviceContext = Resources.Context.DeviceContext;

            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.EnvironmentIBL, TextureSamplerState);
            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.BrdfLut, BrdfSamplerState);
            deviceContext.PSSetSampler(MainShaderSlots.PixelTextures.IrradianceIBL, TextureSamplerState);

            deviceContext.PSSetShaderResource(MainShaderSlots.PixelTextures.EnvironmentIBL, PrefilteredSRV);
            deviceContext.PSSetShaderResource(MainShaderSlots.PixelTextures.BrdfLut, BrdfLutTexture);
            deviceContext.PSSetShaderResource(MainShaderSlots.PixelTextures.IrradianceIBL, IrradianceSRV);
        }


        [StructLayout(LayoutKind.Sequential)]
        private struct PrefilterConstants
        {
            internal static readonly int Size = Marshal.SizeOf<PrefilterConstants>();

            public float Roughness;
            public float SourceResolution;
            public Vector2 Padding;
        }

        private static class ShaderSlots
        {
            public const uint EnvironmentTexture = 0;
            public const uint Sampler = 0;
            public const uint Output = 0;
            public const uint PrefilterConstants = 0;
        }
    }
}
