using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using BCnEncoder.Shared.ImageFiles;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace TransportX.Rendering.Importing
{
    internal class DDSTextureFactory
    {
        private readonly ID3D11Device Device;

        public DDSTextureFactory(ID3D11Device device)
        {
            Device = device;
        }

        private static Format ResolveFormat(DdsFile dds)
        {
            if (dds.header.ddsPixelFormat.IsDxt10Format)
            {
                return (Format)(int)dds.dx10Header.dxgiFormat;
            }

            Format dxgiFormat = (Format)(int)dds.header.ddsPixelFormat.DxgiFormat;
            if (dxgiFormat != Format.Unknown)
            {
                return dxgiFormat;
            }

            return dds.header.ddsPixelFormat.dwFourCc switch
            {
                36 => Format.R16G16B16A16_UNorm,   // D3DFMT_A16B16G16R16
                110 => Format.R16G16B16A16_SNorm,  // D3DFMT_Q16W16V16U16
                111 => Format.R16_Float,           // D3DFMT_R16F
                112 => Format.R16G16_Float,        // D3DFMT_G16R16F
                113 => Format.R16G16B16A16_Float,  // D3DFMT_A16B16G16R16F
                114 => Format.R32_Float,           // D3DFMT_R32F
                115 => Format.R32G32_Float,        // D3DFMT_G32R32F
                116 => Format.R32G32B32A32_Float,  // D3DFMT_A32B32G32A32F
                _ => Format.Unknown,
            };
        }

        private unsafe ID3D11ShaderResourceView Create(DdsFile dds)
        {
            Format format = ResolveFormat(dds);
            if (format == Format.Unknown)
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

            Texture2DDescription textureDesc = new()
            {
                Width = dds.header.dwWidth,
                Height = dds.header.dwHeight,
                MipLevels = (uint)mipCount,
                ArraySize = (uint)faceCount,
                Format = format,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Immutable,
                BindFlags = BindFlags.ShaderResource,
                CPUAccessFlags = CpuAccessFlags.None,
                MiscFlags = isCubemap ? ResourceOptionFlags.TextureCube : ResourceOptionFlags.None,
            };

            SubresourceData[] subresources = new SubresourceData[faceCount * mipCount];
            GCHandle[] handles = new GCHandle[faceCount * mipCount];

            try
            {
                int index = 0;
                for (int face = 0; face < faceCount; face++)
                {
                    DdsMipMap[] mipMaps = dds.Faces[face].MipMaps;
                    for (int mip = 0; mip < mipCount; mip++)
                    {
                        DdsMipMap mipMap = mipMaps[mip];
                        GCHandle handle = GCHandle.Alloc(mipMap.Data, GCHandleType.Pinned);
                        handles[index] = handle;

                        FormatHelper.GetSurfaceInfo(format, mipMap.Width, mipMap.Height, out uint rowPitch, out uint slicePitch, out _);
                        subresources[index] = new SubresourceData(handle.AddrOfPinnedObject(), rowPitch, slicePitch);
                        index++;
                    }
                }

                using ID3D11Texture2D texture = Device.CreateTexture2D(textureDesc, subresources);

                if (isCubemap)
                {
                    ShaderResourceViewDescription srvDesc = new()
                    {
                        Format = format,
                        ViewDimension = ShaderResourceViewDimension.TextureCube,
                        TextureCube = new TextureCubeShaderResourceView
                        {
                            MostDetailedMip = 0,
                            MipLevels = (uint)mipCount,
                        },
                    };
                    return Device.CreateShaderResourceView(texture, srvDesc);
                }

                return Device.CreateShaderResourceView(texture);
            }
            finally
            {
                for (int i = 0; i < handles.Length; i++)
                {
                    if (handles[i].IsAllocated) handles[i].Free();
                }
            }
        }

        public ID3D11ShaderResourceView CreateFromFile(string filePath)
        {
            using FileStream stream = File.OpenRead(filePath);
            DdsFile dds = DdsFile.Load(stream);
            return Create(dds);
        }

        public ID3D11ShaderResourceView CreateFromMemory(ReadOnlySpan<byte> data)
        {
            using MemoryStream stream = new(data.ToArray(), writable: false);
            DdsFile dds = DdsFile.Load(stream);
            return Create(dds);
        }
    }
}
