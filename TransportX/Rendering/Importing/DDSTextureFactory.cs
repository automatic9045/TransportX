using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using BCnEncoder.Shared.ImageFiles;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Importing
{
    internal class DDSTextureFactory
    {
        private readonly GPUDevice Device;

        public DDSTextureFactory(GPUDevice device)
        {
            Device = device;
        }

        private static SDL.GPUTextureFormat MapDxgiFormat(DxgiFormat dxgiFormat) => dxgiFormat switch
        {
            DxgiFormat.DxgiFormatR8Unorm => SDL.GPUTextureFormat.R8Unorm,
            DxgiFormat.DxgiFormatR8Snorm => SDL.GPUTextureFormat.R8Snorm,
            DxgiFormat.DxgiFormatR8G8Unorm => SDL.GPUTextureFormat.R8G8Unorm,
            DxgiFormat.DxgiFormatR8G8Snorm => SDL.GPUTextureFormat.R8G8Snorm,
            DxgiFormat.DxgiFormatR8G8B8A8Unorm => SDL.GPUTextureFormat.R8G8B8A8Unorm,
            DxgiFormat.DxgiFormatR8G8B8A8UnormSrgb => SDL.GPUTextureFormat.R8G8B8A8UnormSRGB,
            DxgiFormat.DxgiFormatR8G8B8A8Snorm => SDL.GPUTextureFormat.R8G8B8A8Snorm,
            DxgiFormat.DxgiFormatB8G8R8A8Unorm => SDL.GPUTextureFormat.B8G8R8A8Unorm,
            DxgiFormat.DxgiFormatB8G8R8A8UnormSrgb => SDL.GPUTextureFormat.B8G8R8A8UnormSRGB,
            DxgiFormat.DxgiFormatR16Unorm => SDL.GPUTextureFormat.R16Unorm,
            DxgiFormat.DxgiFormatR16Snorm => SDL.GPUTextureFormat.R16Snorm,
            DxgiFormat.DxgiFormatR16Float => SDL.GPUTextureFormat.R16Float,
            DxgiFormat.DxgiFormatR16G16Unorm => SDL.GPUTextureFormat.R16G16Unorm,
            DxgiFormat.DxgiFormatR16G16Snorm => SDL.GPUTextureFormat.R16G16Snorm,
            DxgiFormat.DxgiFormatR16G16Float => SDL.GPUTextureFormat.R16G16Float,
            DxgiFormat.DxgiFormatR16G16B16A16Unorm => SDL.GPUTextureFormat.R16G16B16A16Unorm,
            DxgiFormat.DxgiFormatR16G16B16A16Snorm => SDL.GPUTextureFormat.R16G16B16A16Snorm,
            DxgiFormat.DxgiFormatR16G16B16A16Float => SDL.GPUTextureFormat.R16G16B16A16Float,
            DxgiFormat.DxgiFormatR32Float => SDL.GPUTextureFormat.R32Float,
            DxgiFormat.DxgiFormatR32G32Float => SDL.GPUTextureFormat.R32G32Float,
            DxgiFormat.DxgiFormatR32G32B32A32Float => SDL.GPUTextureFormat.R32G32B32A32Float,
            DxgiFormat.DxgiFormatR11G11B10Float => SDL.GPUTextureFormat.R11G11B10UFloat,
            DxgiFormat.DxgiFormatBc1Unorm => SDL.GPUTextureFormat.BC1RGBAUnorm,
            DxgiFormat.DxgiFormatBc1UnormSrgb => SDL.GPUTextureFormat.BC1RGBAUnormSRGB,
            DxgiFormat.DxgiFormatBc2Unorm => SDL.GPUTextureFormat.BC2RGBAUnorm,
            DxgiFormat.DxgiFormatBc2UnormSrgb => SDL.GPUTextureFormat.BC2RGBAUnormSRGB,
            DxgiFormat.DxgiFormatBc3Unorm => SDL.GPUTextureFormat.BC3RGBAUnorm,
            DxgiFormat.DxgiFormatBc3UnormSrgb => SDL.GPUTextureFormat.BC3RGBAUnormSRGB,
            DxgiFormat.DxgiFormatBc4Unorm => SDL.GPUTextureFormat.BC4RUnorm,
            DxgiFormat.DxgiFormatBc5Unorm => SDL.GPUTextureFormat.BC5RGUnorm,
            DxgiFormat.DxgiFormatBc6HUf16 => SDL.GPUTextureFormat.BC6HRGBUFloat,
            DxgiFormat.DxgiFormatBc6HSf16 => SDL.GPUTextureFormat.BC6HRGBFloat,
            DxgiFormat.DxgiFormatBc7Unorm => SDL.GPUTextureFormat.BC7RGBAUnorm,
            DxgiFormat.DxgiFormatBc7UnormSrgb => SDL.GPUTextureFormat.BC7RGBAUnormSRGB,
            _ => SDL.GPUTextureFormat.Invalid,
        };

        private static SDL.GPUTextureFormat ResolveFormat(DdsFile dds)
        {
            if (dds.header.ddsPixelFormat.IsDxt10Format)
            {
                return MapDxgiFormat(dds.dx10Header.dxgiFormat);
            }

            SDL.GPUTextureFormat dxgiFormat = MapDxgiFormat(dds.header.ddsPixelFormat.DxgiFormat);
            if (dxgiFormat != SDL.GPUTextureFormat.Invalid)
            {
                return dxgiFormat;
            }

            return dds.header.ddsPixelFormat.dwFourCc switch
            {
                36 => SDL.GPUTextureFormat.R16G16B16A16Unorm,   // D3DFMT_A16B16G16R16
                110 => SDL.GPUTextureFormat.R16G16B16A16Snorm,  // D3DFMT_Q16W16V16U16
                111 => SDL.GPUTextureFormat.R16Float,           // D3DFMT_R16F
                112 => SDL.GPUTextureFormat.R16G16Float,        // D3DFMT_G16R16F
                113 => SDL.GPUTextureFormat.R16G16B16A16Float,  // D3DFMT_A16B16G16R16F
                114 => SDL.GPUTextureFormat.R32Float,           // D3DFMT_R32F
                115 => SDL.GPUTextureFormat.R32G32Float,        // D3DFMT_G32R32F
                116 => SDL.GPUTextureFormat.R32G32B32A32Float,  // D3DFMT_A32B32G32A32F
                _ => SDL.GPUTextureFormat.Invalid,
            };
        }

        private unsafe GPUTexture Create(DdsFile dds)
        {
            SDL.GPUTextureFormat format = ResolveFormat(dds);
            if (format == SDL.GPUTextureFormat.Invalid)
            {
                throw new NotSupportedException("未対応の DDS フォーマットです。");
            }

            int faceCount = dds.Faces.Count;
            if (faceCount == 0 || dds.Faces[0].MipMaps.Length == 0)
            {
                throw new InvalidDataException("DDS ファイルにテクスチャデータが含まれていません。");
            }

            int mipCount = dds.Faces[0].MipMaps.Length;
            bool isCubemap = dds.header.dwCaps2.HasFlag(HeaderCaps2.Ddscaps2Cubemap) && faceCount == 6;

            SDL.GPUTextureType textureType = isCubemap
                ? SDL.GPUTextureType.TextureTypeCube
                : (1 < faceCount ? SDL.GPUTextureType.TextureType2DArray : SDL.GPUTextureType.TextureType2D);

            nint textureHandle = SDL.CreateGPUTexture(Device.Handle, new SDL.GPUTextureCreateInfo()
            {
                Type = textureType,
                Format = format,
                Usage = SDL.GPUTextureUsageFlags.Sampler,
                Width = dds.header.dwWidth,
                Height = dds.header.dwHeight,
                LayerCountOrDepth = (uint)faceCount,
                NumLevels = (uint)mipCount,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });
            if (textureHandle == nint.Zero)
            {
                throw new InvalidOperationException($"DDS テクスチャの作成に失敗しました: {SDL.GetError()}");
            }

            GPUTexture texture = new(Device, textureHandle);

            uint totalSize = 0;
            for (int face = 0; face < faceCount; face++)
            {
                DdsMipMap[] mipMaps = dds.Faces[face].MipMaps;
                for (int mip = 0; mip < mipCount; mip++)
                {
                    totalSize += (uint)mipMaps[mip].Data.Length;
                }
            }

            nint transferHandle = SDL.CreateGPUTransferBuffer(Device.Handle, new SDL.GPUTransferBufferCreateInfo()
            {
                Usage = SDL.GPUTransferBufferUsage.Upload,
                Size = totalSize,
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
                Span<byte> destination = new(mapped.ToPointer(), (int)totalSize);
                int offset = 0;
                for (int face = 0; face < faceCount; face++)
                {
                    DdsMipMap[] mipMaps = dds.Faces[face].MipMaps;
                    for (int mip = 0; mip < mipCount; mip++)
                    {
                        byte[] mipData = mipMaps[mip].Data;
                        mipData.CopyTo(destination.Slice(offset, mipData.Length));
                        offset += mipData.Length;
                    }
                }
            }
            finally
            {
                SDL.UnmapGPUTransferBuffer(Device.Handle, transferBuffer.Handle);
            }

            GPUCommandBuffer cmd = new(SDL.AcquireGPUCommandBuffer(Device.Handle));
            GPUCopyPass copyPass = new(SDL.BeginGPUCopyPass(cmd.Handle));
            uint uploadOffset = 0;
            for (int face = 0; face < faceCount; face++)
            {
                DdsMipMap[] mipMaps = dds.Faces[face].MipMaps;
                for (int mip = 0; mip < mipCount; mip++)
                {
                    DdsMipMap mipMap = mipMaps[mip];
                    SDL.UploadToGPUTexture(
                        copyPass.Handle,
                        new SDL.GPUTextureTransferInfo()
                        {
                            TransferBuffer = transferBuffer.Handle,
                            Offset = uploadOffset,
                            PixelsPerRow = 0,
                            RowsPerLayer = 0,
                        },
                        new SDL.GPUTextureRegion()
                        {
                            Texture = texture.Handle,
                            MipLevel = (uint)mip,
                            Layer = (uint)face,
                            X = 0,
                            Y = 0,
                            Z = 0,
                            W = mipMap.Width,
                            H = mipMap.Height,
                            D = 1,
                        },
                        false);
                    uploadOffset += (uint)mipMap.Data.Length;
                }
            }
            SDL.EndGPUCopyPass(copyPass.Handle);
            SDL.SubmitGPUCommandBuffer(cmd.Handle);

            return texture;
        }

        public GPUTexture CreateFromFile(string filePath)
        {
            using FileStream stream = File.OpenRead(filePath);
            DdsFile dds = DdsFile.Load(stream);
            return Create(dds);
        }

        public GPUTexture CreateFromMemory(ReadOnlySpan<byte> data)
        {
            using MemoryStream stream = new(data.ToArray(), writable: false);
            DdsFile dds = DdsFile.Load(stream);
            return Create(dds);
        }
    }
}
