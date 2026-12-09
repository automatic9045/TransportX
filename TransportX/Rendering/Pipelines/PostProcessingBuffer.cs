using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;

namespace TransportX.Rendering.Pipelines
{
    public class PostProcessingBuffer : IDisposable
    {
        private const int StagingTextureCount = 2;
        private const int BloomMipCount = 5;


        private readonly ID3D11DeviceContext Context;
        private readonly ID3D11DepthStencilView DepthStencil;

        public SizeI Size { get; }

        public RenderTexture AmbientBuffer { get; }
        public RenderTexture DirectionalBuffer { get; }
        public RenderTexture ResolvedHdrBuffer { get; }
        public RenderTexture RawShadowDepthBuffer { get; }

        public RenderTexture LuminanceBuffer { get; }
        public ID3D11UnorderedAccessView LuminanceUAV { get; }
        public ID3D11Buffer HistogramBuffer { get; }
        public ID3D11UnorderedAccessView HistogramUAV { get; }
        public IReadOnlyList<ID3D11Texture2D> StagingTextures { get; }
        public IReadOnlyList<ID3D11Texture2D> DepthStagingTextures { get; }

        public IReadOnlyList<RenderTexture> BloomMips { get; }
        public RenderTexture LdrBuffer { get; }

        public PostProcessingBuffer(ID3D11DeviceContext context, ID3D11DepthStencilView depthStencil, SizeI size)
        {
            Context = context;
            DepthStencil = depthStencil;
            Size = size;

            Texture2DDescription desc = new()
            {
                Width = (uint)size.Width,
                Height = (uint)size.Height,
                MipLevels = 1,
                ArraySize = 1,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
            };

            desc.Format = Format.R11G11B10_Float;
            AmbientBuffer = new RenderTexture(Context.Device, desc);
            DirectionalBuffer = new RenderTexture(Context.Device, desc);
            ResolvedHdrBuffer = new RenderTexture(Context.Device, desc);

            desc.Format = Format.R16G16_Float;
            RawShadowDepthBuffer = new RenderTexture(Context.Device, desc);

            Texture2DDescription luminanceDesc = new()
            {
                Width = 1,
                Height = 1,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.R16_Float,
                SampleDescription = new SampleDescription(1, 0),
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource | BindFlags.UnorderedAccess,
                Usage = ResourceUsage.Default,
            };
            LuminanceBuffer = new RenderTexture(Context.Device, luminanceDesc);
            LuminanceUAV = Context.Device.CreateUnorderedAccessView(LuminanceBuffer.Texture);

            BufferDescription histogramDesc = new()
            {
                ByteWidth = 64 * sizeof(uint),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.UnorderedAccess,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = ResourceOptionFlags.BufferAllowRawViews,
            };
            HistogramBuffer = Context.Device.CreateBuffer(histogramDesc);
            UnorderedAccessViewDescription histogramUavDesc = new()
            {
                Format = Format.R32_Typeless,
                ViewDimension = UnorderedAccessViewDimension.Buffer,
                Buffer = new BufferUnorderedAccessView()
                {
                    FirstElement = 0,
                    NumElements = 64,
                    Flags = BufferUnorderedAccessViewFlags.Raw,
                },
            };
            HistogramUAV = Context.Device.CreateUnorderedAccessView(HistogramBuffer, histogramUavDesc);

            Texture2DDescription stagingDesc = new()
            {
                Width = 1,
                Height = 1,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.R16_Float,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                CPUAccessFlags = CpuAccessFlags.Read,
            };
            ID3D11Texture2D[] stagingTextures = new ID3D11Texture2D[StagingTextureCount];
            Texture2DDescription depthStagingDesc = stagingDesc with
            {
                Format = Format.R16G16_Float,
            };
            ID3D11Texture2D[] depthStagingTextures = new ID3D11Texture2D[StagingTextureCount];
            for (int i = 0; i < StagingTextureCount; i++)
            {
                stagingTextures[i] = Context.Device.CreateTexture2D(stagingDesc);
                depthStagingTextures[i] = Context.Device.CreateTexture2D(depthStagingDesc);
            }
            StagingTextures = stagingTextures;
            DepthStagingTextures = depthStagingTextures;

            desc.Format = Format.R11G11B10_Float;
            RenderTexture[] bloomMips = new RenderTexture[BloomMipCount];
            uint mipWidth = (uint)size.Width / 2;
            uint mipHeight = (uint)size.Height / 2;
            for (int i = 0; i < BloomMipCount; i++)
            {
                desc.Width = uint.Max(1, mipWidth);
                desc.Height = uint.Max(1, mipHeight);

                bloomMips[i] = new RenderTexture(Context.Device, desc);

                mipWidth /= 2;
                mipHeight /= 2;
            }
            BloomMips = bloomMips;

            desc = desc with
            {
                Width = (uint)size.Width,
                Height = (uint)size.Height,
                Format = Format.R8G8B8A8_Typeless,
            };
            RenderTargetViewDescription ldrRtvDesc = new()
            {
                Format = Format.R8G8B8A8_UNorm_SRgb,
                ViewDimension = RenderTargetViewDimension.Texture2D,
            };
            ShaderResourceViewDescription ldrSrvDesc = new()
            {
                Format = Format.R8G8B8A8_UNorm,
                ViewDimension = ShaderResourceViewDimension.Texture2D,
                Texture2D = new Texture2DShaderResourceView()
                {
                    MipLevels = 1,
                    MostDetailedMip = 0,
                },
            };
            LdrBuffer = new RenderTexture(Context.Device, desc, ldrRtvDesc, ldrSrvDesc);
        }

        public void Dispose()
        {
            AmbientBuffer.Dispose();
            DirectionalBuffer.Dispose();
            ResolvedHdrBuffer.Dispose();
            RawShadowDepthBuffer.Dispose();

            LuminanceUAV.Dispose();
            LuminanceBuffer.Dispose();
            HistogramUAV.Dispose();
            HistogramBuffer.Dispose();
            for (int i = 0; i < StagingTextureCount; i++)
            {
                StagingTextures[i].Dispose();
                DepthStagingTextures[i].Dispose();
            }

            for (int i = 0; i < BloomMipCount; i++) BloomMips[i].Dispose();
            LdrBuffer.Dispose();
        }

        public void Initialize()
        {
            ReadOnlySpan<ID3D11RenderTargetView> renderTargets = [
                AmbientBuffer.RenderTargetView,
                DirectionalBuffer.RenderTargetView,
                RawShadowDepthBuffer.RenderTargetView
            ];
            Context.OMSetRenderTargets(renderTargets, DepthStencil);

            Context.ClearRenderTargetView(AmbientBuffer.RenderTargetView, Colors.Gray);
            Context.ClearRenderTargetView(DirectionalBuffer.RenderTargetView, Colors.Black);
            Context.ClearRenderTargetView(RawShadowDepthBuffer.RenderTargetView, new Color4(1, float.PositiveInfinity, 0, 0));
            Context.ClearDepthStencilView(DepthStencil, DepthStencilClearFlags.Depth | DepthStencilClearFlags.Stencil, 1, 0);
        }
    }
}
