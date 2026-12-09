using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Diagnostics;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Importing
{
    internal class RawTextureFactory
    {
        public static void ReportIfNpot(int width, int height, IErrorCollector errorCollector)
        {
            if (!IsPowerOfTwo(width) || !IsPowerOfTwo(height))
            {
                Error error = new(ErrorLevel.Warning, $"テクスチャサイズ ({width}x{height}) が 2 の累乗ではありません。パフォーマンスが低下する可能性があります。", null);
                errorCollector.Report(error);
            }


            static bool IsPowerOfTwo(int x) => 0 < x && (x & (x - 1)) == 0;
        }


        private readonly GPUDevice Device;

        public RawTextureFactory(GPUDevice device)
        {
            Device = device;
        }

        public unsafe GPUTexture Create(in Description desc)
        {
            uint maxDim = uint.Max(desc.Width, desc.Height);
            uint mipLevels = uint.Log2(maxDim) + 1;

            SDL.GPUTextureCreateInfo textureInfo = new()
            {
                Type = SDL.GPUTextureType.TextureType2D,
                Format = desc.IsLinear ? SDL.GPUTextureFormat.B8G8R8A8Unorm : SDL.GPUTextureFormat.B8G8R8A8UnormSRGB,
                Usage = SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ColorTarget,
                Width = desc.Width,
                Height = desc.Height,
                LayerCountOrDepth = 1,
                NumLevels = mipLevels,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            };

            nint textureHandle = SDL.CreateGPUTexture(Device.Handle, textureInfo);
            if (textureHandle == nint.Zero)
            {
                throw new InvalidOperationException($"GPU テクスチャの作成に失敗しました: {SDL.GetError()}");
            }

            GPUTexture texture = new(Device, textureHandle);

            uint rowBytes = desc.Width * 4;
            uint uploadSize = rowBytes * desc.Height;
            nint transferHandle = SDL.CreateGPUTransferBuffer(Device.Handle, new SDL.GPUTransferBufferCreateInfo()
            {
                Usage = SDL.GPUTransferBufferUsage.Upload,
                Size = uploadSize,
            });
            if (transferHandle == nint.Zero)
            {
                texture.Dispose();
                throw new InvalidOperationException($"転送バッファの作成に失敗しました: {SDL.GetError()}");
            }

            using GPUTransferBuffer transferBuffer = new(Device, transferHandle);
            nint mapped = SDL.MapGPUTransferBuffer(Device.Handle, transferBuffer.Handle, false);
            try
            {
                ReadOnlySpan<byte> source = new(desc.SrcData.ToPointer(), (int)(desc.SrcRowPitch * desc.Height));
                Span<byte> destination = new(mapped.ToPointer(), (int)uploadSize);
                if (desc.SrcRowPitch == rowBytes)
                {
                    source[..(int)uploadSize].CopyTo(destination);
                }
                else
                {
                    int srcRowPitch = (int)desc.SrcRowPitch;
                    int dstRowBytes = (int)rowBytes;
                    for (int y = 0; y < (int)desc.Height; y++)
                    {
                        source.Slice(y * srcRowPitch, dstRowBytes).CopyTo(destination.Slice(y * dstRowBytes, dstRowBytes));
                    }
                }
            }
            finally
            {
                SDL.UnmapGPUTransferBuffer(Device.Handle, transferBuffer.Handle);
            }

            GPUCommandBuffer cmd = new(SDL.AcquireGPUCommandBuffer(Device.Handle));
            GPUCopyPass copyPass = new(SDL.BeginGPUCopyPass(cmd.Handle));
            SDL.UploadToGPUTexture(
                copyPass.Handle,
                new SDL.GPUTextureTransferInfo()
                {
                    TransferBuffer = transferBuffer.Handle,
                    Offset = 0,
                    PixelsPerRow = desc.Width,
                    RowsPerLayer = desc.Height,
                },
                new SDL.GPUTextureRegion()
                {
                    Texture = texture.Handle,
                    MipLevel = 0,
                    Layer = 0,
                    X = 0,
                    Y = 0,
                    Z = 0,
                    W = desc.Width,
                    H = desc.Height,
                    D = 1,
                },
                false);
            SDL.EndGPUCopyPass(copyPass.Handle);

            if (1 < mipLevels)
            {
                SDL.GenerateMipmapsForGPUTexture(cmd.Handle, texture.Handle);
            }

            SDL.SubmitGPUCommandBuffer(cmd.Handle);
            return texture;
        }


        internal readonly struct Description
        {
            public required uint Width { get; init; }
            public required uint Height { get; init; }
            public required bool IsLinear { get; init; }
            public required nint SrcData { get; init; }
            public required uint SrcRowPitch { get; init; }
            public required uint SrcDepthPitch { get; init; }
        }
    }
}
