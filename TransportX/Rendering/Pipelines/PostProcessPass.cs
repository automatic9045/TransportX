using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;

using TransportX.Environment;
using TransportX.Rendering.Backend;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class PostProcessPass : IRenderPass
    {
        private readonly List<IDisposable> DXResources = [];

        private readonly RenderResourceSet Resources;

        private readonly ID3D11SamplerState SamplerState;
        private readonly ID3D11Buffer PostProcessBuffer;
        private readonly ID3D11Buffer BlurBuffer;

        private readonly ID3D11ComputeShader LuminanceHistogramShader;
        private readonly ID3D11ComputeShader LuminanceAverageShader;

        private readonly GraphicsPipelineState DeferredLightingState;
        private readonly GraphicsPipelineState ExtractState;
        private readonly GraphicsPipelineState DownsampleState;
        private readonly GraphicsPipelineState UpsampleState;
        private readonly GraphicsPipelineState CompositeState;
        private readonly GraphicsPipelineState FxaaState;

        private PostProcessingBuffer? Buffer = null;

        private int StagingIndex = -1;
        private bool IsExposureInitialized = false;
        private float Exposure = 1;

        public float? CenterDepth { get; private set; } = null;

        public PostProcessPass(RenderResourceSet resources)
        {
            Resources = resources;
            ID3D11Device device = Resources.Context.DeviceContext.Device;


            SamplerDescription samplerDesc = new()
            {
                Filter = Filter.MinMagMipLinear,
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp,
            };
            SamplerState = device.CreateSamplerState(samplerDesc);
            DXResources.Add(SamplerState);

            BufferDescription postProcessBufferDesc = new()
            {
                Usage = ResourceUsage.Default,
                ByteWidth = (uint)PostProcessConstants.Size,
                BindFlags = BindFlags.ConstantBuffer,
                CPUAccessFlags = 0,
            };
            PostProcessBuffer = device.CreateBuffer(postProcessBufferDesc);
            DXResources.Add(PostProcessBuffer);

            BufferDescription blurBufferDesc = new()
            {
                Usage = ResourceUsage.Default,
                ByteWidth = (uint)BlurConstants.Size,
                BindFlags = BindFlags.ConstantBuffer,
                CPUAccessFlags = 0,
            };
            BlurBuffer = device.CreateBuffer(blurBufferDesc);
            DXResources.Add(BlurBuffer);


            using Blob vsBlob = ShaderFactory.CompileFromResource("PostProcess.VS.hlsl", "main", "VS", "vs_5_0");
            ID3D11VertexShader vertexShader = device.CreateVertexShader(vsBlob);
            DXResources.Add(vertexShader);

            BlendDescription upsampleBlendDesc = new()
            {
                AlphaToCoverageEnable = false,
                IndependentBlendEnable = false,
            };
            upsampleBlendDesc.RenderTarget[0] = new RenderTargetBlendDescription()
            {
                BlendEnable = true,
                SourceBlend = Blend.BlendFactor,
                DestinationBlend = Blend.InverseBlendFactor,
                BlendOperation = BlendOperation.Add,
                SourceBlendAlpha = Blend.One,
                DestinationBlendAlpha = Blend.Zero,
                BlendOperationAlpha = BlendOperation.Add,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            ID3D11BlendState upsampleBlendState = device.CreateBlendState(upsampleBlendDesc);
            DXResources.Add(upsampleBlendState);

            BlendDescription opaqueBlendDesc = new();
            opaqueBlendDesc.RenderTarget[0] = new RenderTargetBlendDescription()
            {
                BlendEnable = false,
                RenderTargetWriteMask = ColorWriteEnable.All,
            };
            ID3D11BlendState opaqueBlendState = device.CreateBlendState(opaqueBlendDesc);
            DXResources.Add(opaqueBlendState);

            GraphicsPipelineState baseState = new()
            {
                VertexShader = vertexShader,
                PixelShader = null,
                InputLayout = null,

                RasterizerState = null,
                BlendState = null,
                DepthStencilState = null,
            };


            using Blob deferredLightingPSBlob = ShaderFactory.CompileFromResource("PostProcess.DeferredLightingPS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader deferredLightingPixelShader = device.CreatePixelShader(deferredLightingPSBlob);
            DXResources.Add(deferredLightingPixelShader);

            DeferredLightingState = baseState with
            {
                PixelShader = deferredLightingPixelShader,
                BlendState = opaqueBlendState,
            };


            using Blob luminanceHistogramCSBlob = ShaderFactory.CompileFromResource("PostProcess.LuminanceHistogramCS.hlsl", "main", "CS", "cs_5_0");
            LuminanceHistogramShader = device.CreateComputeShader(luminanceHistogramCSBlob);
            DXResources.Add(LuminanceHistogramShader);

            using Blob luminanceAverageCSBlob = ShaderFactory.CompileFromResource("PostProcess.LuminanceAverageCS.hlsl", "main", "CS", "cs_5_0");
            LuminanceAverageShader = device.CreateComputeShader(luminanceAverageCSBlob);
            DXResources.Add(LuminanceAverageShader);


            using Blob extractPSBlob = ShaderFactory.CompileFromResource("PostProcess.ExtractPS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader extractPixelShader = device.CreatePixelShader(extractPSBlob);
            DXResources.Add(extractPixelShader);

            ExtractState = baseState with
            {
                PixelShader = extractPixelShader,
                BlendState = opaqueBlendState,
            };


            using Blob downsamplePSBlob = ShaderFactory.CompileFromResource("PostProcess.DownsamplePS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader downsamplePixelShader = device.CreatePixelShader(downsamplePSBlob);
            DXResources.Add(downsamplePixelShader);

            DownsampleState = baseState with
            {
                PixelShader = downsamplePixelShader,
                BlendState = opaqueBlendState,
            };


            using Blob compositePSBlob = ShaderFactory.CompileFromResource("PostProcess.CompositePS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader compositePixelShader = device.CreatePixelShader(compositePSBlob);
            DXResources.Add(compositePixelShader);

            CompositeState = baseState with
            {
                PixelShader = compositePixelShader,
                BlendState = opaqueBlendState,
            };


            using Blob fxaaPSBlob = ShaderFactory.CompileFromResource("PostProcess.FxaaPS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader fxaaPixelShader = device.CreatePixelShader(fxaaPSBlob);
            DXResources.Add(fxaaPixelShader);

            FxaaState = baseState with
            {
                PixelShader = fxaaPixelShader,
                BlendState = opaqueBlendState,
            };


            using Blob upsamplePSBlob = ShaderFactory.CompileFromResource("PostProcess.UpsamplePS.hlsl", "main", "PS", "ps_5_0");
            ID3D11PixelShader upsamplePixelShader = device.CreatePixelShader(upsamplePSBlob);
            DXResources.Add(upsamplePixelShader);

            UpsampleState = baseState with
            {
                PixelShader = upsamplePixelShader,
                BlendState = upsampleBlendState,
                BlendFactor = new Color4(0.5f, 0.5f, 0.5f, 1),
            };
        }

        public void Dispose()
        {
            Buffer?.Dispose();

            foreach (IDisposable resource in DXResources)
            {
                resource.Dispose();
            }
        }

        public void Reset()
        {
            Buffer?.Dispose();
            Buffer = null;
            StagingIndex = -1;
            CenterDepth = null;
        }

        public void Setup(ID3D11DepthStencilView depthStencil, SizeI size)
        {
            if (Buffer is null || size != Buffer.Size)
            {
                Buffer?.Dispose();
                Buffer = new PostProcessingBuffer(Resources.Context.DeviceContext, depthStencil, size);
            }

            Buffer.Initialize();
        }

        public void Execute(in RenderPassContext context, WorldBase world)
        {
            if (Buffer is null) return;

            ID3D11DeviceContext deviceContext = Resources.Context.DeviceContext;
            deviceContext.PSSetSamplers(ShaderSlots.Sampler, 2, [SamplerState, SamplerState]);


            // 1. Deferred Lighting

            Resources.Context.ApplyState(DeferredLightingState);

            deviceContext.OMSetRenderTargets(Buffer.ResolvedHdrBuffer.RenderTargetView, null);
            deviceContext.RSSetViewport(0, 0, Buffer.Size.Width, Buffer.Size.Height);

            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.Ambient, Buffer.AmbientBuffer.ShaderResourceView);
            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.Directional, Buffer.DirectionalBuffer.ShaderResourceView);
            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.RawShadow, Buffer.RawShadowDepthBuffer.ShaderResourceView);
            deviceContext.Draw(3, 0);
            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.Ambient, null!);
            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.Directional, null!);
            deviceContext.PSSetShaderResource(ShaderSlots.DeferredLighting.RawShadow, null!);


            // 2. Luminance Extraction (Compute Shader Histogram)

            deviceContext.OMSetRenderTargets((ID3D11RenderTargetView)null!, null);
            deviceContext.ClearUnorderedAccessView(Buffer.HistogramUAV, Int4.Zero);

            deviceContext.CSSetShader(LuminanceHistogramShader);
            deviceContext.CSSetShaderResource(ShaderSlots.LuminanceHistogram.Hdr, Buffer.ResolvedHdrBuffer.ShaderResourceView);
            deviceContext.CSSetShaderResource(ShaderSlots.LuminanceHistogram.RawShadowDepth, Buffer.RawShadowDepthBuffer.ShaderResourceView);
            deviceContext.CSSetUnorderedAccessView(ShaderSlots.LuminanceHistogram.Histogram, Buffer.HistogramUAV);

            uint groupsX = (uint)(((Buffer.Size.Width + 1) / 2 + 15) / 16);
            uint groupsY = (uint)(((Buffer.Size.Height + 1) / 2 + 15) / 16);
            deviceContext.Dispatch(groupsX, groupsY, 1);

            deviceContext.CSSetShaderResource(ShaderSlots.LuminanceHistogram.Hdr, null!);
            deviceContext.CSSetShaderResource(ShaderSlots.LuminanceHistogram.RawShadowDepth, null!);

            deviceContext.CSSetShader(LuminanceAverageShader);
            deviceContext.CSSetUnorderedAccessView(ShaderSlots.LuminanceAverage.Luminance, Buffer.LuminanceUAV);
            deviceContext.CSSetUnorderedAccessView(ShaderSlots.LuminanceAverage.Histogram, Buffer.HistogramUAV);
            deviceContext.Dispatch(1, 1, 1);

            deviceContext.CSSetUnorderedAccessView(ShaderSlots.LuminanceAverage.Luminance, null!);
            deviceContext.CSSetUnorderedAccessView(ShaderSlots.LuminanceAverage.Histogram, null!);
            deviceContext.CSSetShader(null!);

            int writeIndex = StagingIndex < 0 ? 0 : 1 - StagingIndex;
            deviceContext.CopyResource(Buffer.StagingTextures[writeIndex], Buffer.LuminanceBuffer.Texture);

            int centerX = Buffer.Size.Width / 2;
            int centerY = Buffer.Size.Height / 2;
            deviceContext.CopySubresourceRegion(Buffer.DepthStagingTextures[writeIndex], 0, 0, 0, 0, Buffer.RawShadowDepthBuffer.Texture, 0, new Box(centerX, centerY, 0, centerX + 1, centerY + 1, 1));

            EnvironmentProfile environment = world.DefaultEnvironment;
            if (0 <= StagingIndex)
            {
                int readIndex = StagingIndex;
                MappedSubresource map = deviceContext.Map(Buffer.StagingTextures[readIndex], 0, MapMode.Read, MapFlags.None);
                float sceneLuminanceLog = (float)map.AsSpan<Half>(1)[0];
                deviceContext.Unmap(Buffer.StagingTextures[readIndex], 0);

                MappedSubresource depthMap = deviceContext.Map(Buffer.DepthStagingTextures[readIndex], 0, MapMode.Read, MapFlags.None);
                float centerDepth = (float)depthMap.AsSpan<Half>(2)[1];
                deviceContext.Unmap(Buffer.DepthStagingTextures[readIndex], 0);
                CenterDepth = float.IsFinite(centerDepth) && 0 < centerDepth ? centerDepth : null;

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

            StagingIndex = writeIndex;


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
            deviceContext.UpdateSubresource(postProcessConstants, PostProcessBuffer);


            // 3. Extract

            Resources.Context.ApplyState(ExtractState);
            deviceContext.PSSetConstantBuffer(ShaderSlots.Constant, PostProcessBuffer);

            deviceContext.OMSetRenderTargets(Buffer.BloomMips[0].RenderTargetView, null);
            deviceContext.RSSetViewport(0, 0, Buffer.BloomMips[0].Size.Width, Buffer.BloomMips[0].Size.Height);

            deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, Buffer.ResolvedHdrBuffer.ShaderResourceView);
            deviceContext.Draw(3, 0);
            deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, null!);


            // 4. Downsample

            Resources.Context.ApplyState(DownsampleState);
            deviceContext.PSSetConstantBuffer(ShaderSlots.Constant, BlurBuffer);

            for (int i = 0; i < Buffer.BloomMips.Count - 1; i++)
            {
                int next = i + 1;
                deviceContext.OMSetRenderTargets(Buffer.BloomMips[next].RenderTargetView, null);
                deviceContext.RSSetViewport(0, 0, Buffer.BloomMips[next].Size.Width, Buffer.BloomMips[next].Size.Height);

                BlurConstants blur = new()
                {
                    TexelSize = new Vector2(1f / Buffer.BloomMips[i].Size.Width, 1f / Buffer.BloomMips[i].Size.Height),
                    BloomScatter = 1,
                    IsFirstPass = i == 0 ? 1u : 0u,
                };
                deviceContext.UpdateSubresource(blur, BlurBuffer);

                deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, Buffer.BloomMips[i].ShaderResourceView);
                deviceContext.Draw(3, 0);
                deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, null!);
            }


            // 5. Upsample

            Resources.Context.ApplyState(UpsampleState);

            for (int i = Buffer.BloomMips.Count - 1; 0 < i; i--)
            {
                int prev = i - 1;
                deviceContext.OMSetRenderTargets(Buffer.BloomMips[prev].RenderTargetView, null);
                deviceContext.RSSetViewport(0, 0, Buffer.BloomMips[prev].Size.Width, Buffer.BloomMips[prev].Size.Height);

                BlurConstants blur = new()
                {
                    TexelSize = new Vector2(1f / Buffer.BloomMips[i].Size.Width, 1f / Buffer.BloomMips[i].Size.Height),
                    BloomScatter = postProcessConstants.BloomScatter,
                };
                deviceContext.UpdateSubresource(blur, BlurBuffer);

                deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, Buffer.BloomMips[i].ShaderResourceView);
                deviceContext.Draw(3, 0);
                deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, null!);
            }


            // 6. Composite

            Resources.Context.ApplyState(CompositeState);
            deviceContext.PSSetConstantBuffer(ShaderSlots.Constant, PostProcessBuffer);

            deviceContext.OMSetRenderTargets(Buffer.LdrBuffer.RenderTargetView, null);
            deviceContext.RSSetViewport(0, 0, Buffer.Size.Width, Buffer.Size.Height);

            deviceContext.PSSetShaderResource(ShaderSlots.Composite.Hdr, Buffer.ResolvedHdrBuffer.ShaderResourceView);
            deviceContext.PSSetShaderResource(ShaderSlots.Composite.Bloom, Buffer.BloomMips[0].ShaderResourceView);
            deviceContext.Draw(3, 0);
            deviceContext.PSSetShaderResource(ShaderSlots.Composite.Hdr, null!);
            deviceContext.PSSetShaderResource(ShaderSlots.Composite.Bloom, null!);


            // 7. FXAA (Antialiasing)

            Resources.Context.ApplyState(FxaaState);

            deviceContext.OMSetRenderTargets(context.Surface.RenderTarget!, null);
            deviceContext.RSSetViewport(0, 0, Buffer.Size.Width, Buffer.Size.Height);

            deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, Buffer.LdrBuffer.ShaderResourceView);
            deviceContext.Draw(3, 0);
            deviceContext.PSSetShaderResource(ShaderSlots.InputTexture, null!);
        }


        [StructLayout(LayoutKind.Sequential)]
        public struct BlurConstants
        {
            internal static readonly int Size = Marshal.SizeOf<BlurConstants>();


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
            public const uint Sampler = 0;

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
                public const uint Histogram = 0;
            }

            public static class LuminanceAverage
            {
                public const uint Luminance = 0;
                public const uint Histogram = 1;
            }

            public static class Composite
            {
                public const uint Hdr = 0;
                public const uint Bloom = 1;
            }
        }
    }
}
