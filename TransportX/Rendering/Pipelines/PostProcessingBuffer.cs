using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    public class PostProcessingBuffer : IDisposable
    {
        private const int BloomMipCount = 5;


        public SizeI Size { get; }

        public RenderTarget AmbientBuffer { get; }
        public RenderTarget DirectionalBuffer { get; }
        public RenderTarget ResolvedHdrBuffer { get; }
        public RenderTarget RawShadowDepthBuffer { get; }

        public GPUTexture LuminanceBuffer { get; }
        public GPUBuffer HistogramBuffer { get; }

        public IReadOnlyList<RenderTarget> BloomMips { get; }
        public RenderTarget LdrBuffer { get; }

        public PostProcessingBuffer(GPUDevice device, SizeI size)
        {
            Size = size;

            try
            {
                SDL.GPUTextureCreateInfo desc = new()
                {
                    Type = SDL.GPUTextureType.TextureType2D,
                    Width = (uint)size.Width,
                    Height = (uint)size.Height,
                    LayerCountOrDepth = 1,
                    NumLevels = 1,
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                    Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.GraphicsStorageRead,
                    Format = SDL.GPUTextureFormat.R11G11B10UFloat,
                };

                AmbientBuffer = new RenderTarget(device, desc);
                DirectionalBuffer = new RenderTarget(device, desc);

                desc.Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ComputeStorageRead;
                ResolvedHdrBuffer = new RenderTarget(device, desc);

                desc.Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.GraphicsStorageRead | SDL.GPUTextureUsageFlags.ComputeStorageRead;
                desc.Format = SDL.GPUTextureFormat.R16G16Float;
                RawShadowDepthBuffer = new RenderTarget(device, desc);

                LuminanceBuffer = new GPUTexture(device, new SDL.GPUTextureCreateInfo()
                {
                    Type = SDL.GPUTextureType.TextureType2D,
                    Format = SDL.GPUTextureFormat.R16Float,
                    Usage = SDL.GPUTextureUsageFlags.ComputeStorageWrite,
                    Width = 1,
                    Height = 1,
                    LayerCountOrDepth = 1,
                    NumLevels = 1,
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                });

                uint[] zeroHistogram = new uint[64];
                HistogramBuffer = GPUTransfer.CreateAndUploadBuffer<uint>(device, SDL.GPUBufferUsageFlags.ComputeStorageWrite, zeroHistogram);

                SDL.GPUTextureCreateInfo bloomDesc = new()
                {
                    Type = SDL.GPUTextureType.TextureType2D,
                    Format = SDL.GPUTextureFormat.R11G11B10UFloat,
                    Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
                    LayerCountOrDepth = 1,
                    NumLevels = 1,
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                };
                RenderTarget[] bloomMips = new RenderTarget[BloomMipCount];
                uint mipWidth = (uint)size.Width / 2;
                uint mipHeight = (uint)size.Height / 2;
                for (int i = 0; i < BloomMipCount; i++)
                {
                    bloomDesc.Width = uint.Max(1, mipWidth);
                    bloomDesc.Height = uint.Max(1, mipHeight);
                    bloomMips[i] = new RenderTarget(device, bloomDesc);

                    mipWidth /= 2;
                    mipHeight /= 2;
                }
                BloomMips = bloomMips;

                LdrBuffer = new RenderTarget(device, new SDL.GPUTextureCreateInfo()
                {
                    Type = SDL.GPUTextureType.TextureType2D,
                    Format = SDL.GPUTextureFormat.R8G8B8A8Unorm,
                    Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
                    Width = (uint)size.Width,
                    Height = (uint)size.Height,
                    LayerCountOrDepth = 1,
                    NumLevels = 1,
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                });
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            AmbientBuffer?.Dispose();
            DirectionalBuffer?.Dispose();
            ResolvedHdrBuffer?.Dispose();
            RawShadowDepthBuffer?.Dispose();

            LuminanceBuffer?.Dispose();
            HistogramBuffer?.Dispose();

            if (BloomMips is not null)
            {
                for (int i = 0; i < BloomMips.Count; i++) BloomMips[i]?.Dispose();
            }
            LdrBuffer?.Dispose();
        }
    }
}
