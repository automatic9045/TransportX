using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SkiaSharp;
using Vortice.Direct3D11;

using TransportX.Diagnostics;

namespace TransportX.Rendering.Importing
{
    internal class SkiaTextureFactory
    {
        private static readonly SKSamplingOptions CubicSampling = new(SKCubicResampler.CatmullRom);

        private readonly RawTextureFactory RawFactory;

        public SkiaTextureFactory(ID3D11DeviceContext context)
        {
            RawFactory = new RawTextureFactory(context);
        }

        public ID3D11ShaderResourceView CreateFromFile(string filePath, bool isLinear, IErrorCollector errorCollector)
        {
            IErrorCollector textureErrorCollector = IErrorCollector.Default();
            textureErrorCollector.Reported += (sender, e) =>
            {
                Error error = e.Error.ChangeSource(filePath);
                errorCollector.Report(error);
            };

            using FileStream stream = File.OpenRead(filePath);
            using SKCodec codec = SKCodec.Create(stream) ?? throw new InvalidDataException($"画像ファイル '{filePath}' をデコードできませんでした。");
            return Create(codec, isLinear, textureErrorCollector);
        }

        public ID3D11ShaderResourceView CreateFromMemory(ReadOnlySpan<byte> data, bool isLinear, IErrorCollector errorCollector)
        {
            using SKData skData = SKData.CreateCopy(data);
            using SKCodec codec = SKCodec.Create(skData) ?? throw new InvalidDataException("埋め込み画像データをデコードできませんでした。");
            return Create(codec, isLinear, errorCollector);
        }

        private unsafe ID3D11ShaderResourceView Create(SKCodec codec, bool isLinear, IErrorCollector errorCollector)
        {
            int width = codec.Info.Width;
            int height = codec.Info.Height;
            RawTextureFactory.ReportIfNpot(width, height, errorCollector);

            using SKColorSpace? srgbSpace = isLinear ? null : SKColorSpace.CreateSrgb();
            SKImageInfo targetInfo = new(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul, srgbSpace);

            uint stride = (uint)width * 4;
            uint bufferSize = stride * (uint)height;
            void* pBuffer = NativeMemory.Alloc(bufferSize);

            try
            {
                SKCodecResult result = codec.GetPixels(targetInfo, (nint)pBuffer);
                if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                {
                    throw new InvalidDataException($"画像のピクセル展開に失敗しました: {result}");
                }

                RawTextureFactory.Description desc = new()
                {
                    Width = (uint)width,
                    Height = (uint)height,
                    IsLinear = isLinear,
                    SrcData = (nint)pBuffer,
                    SrcRowPitch = stride,
                    SrcDepthPitch = bufferSize,
                };

                return RawFactory.Create(desc);
            }
            finally
            {
                NativeMemory.Free(pBuffer);
            }
        }

        public unsafe ID3D11ShaderResourceView CreateFromMerged(Stream? rStream, Stream? gStream, Stream? bStream, bool isLinear, IErrorCollector errorCollector)
        {
            using SKBitmap? bBitmap = bStream is null ? null : DecodeBitmap(bStream);
            using SKBitmap? gBitmap = gStream is null ? null : DecodeBitmap(gStream);
            using SKBitmap? rBitmap = rStream is null ? null : DecodeBitmap(rStream);

            int width = 1, height = 1;
            if (bBitmap is not null) (width, height) = (int.Max(width, bBitmap.Width), int.Max(height, bBitmap.Height));
            if (gBitmap is not null) (width, height) = (int.Max(width, gBitmap.Width), int.Max(height, gBitmap.Height));
            if (rBitmap is not null) (width, height) = (int.Max(width, rBitmap.Width), int.Max(height, rBitmap.Height));

            RawTextureFactory.ReportIfNpot(width, height, errorCollector);

            SKImageInfo targetInfo = new(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
            SKBitmap? bResized = bBitmap is null ? null : ResizeIfNeeded(bBitmap, targetInfo);
            SKBitmap? gResized = gBitmap is null ? null : ResizeIfNeeded(gBitmap, targetInfo);
            SKBitmap? rResized = rBitmap is null ? null : ResizeIfNeeded(rBitmap, targetInfo);

            try
            {
                uint stride = (uint)width * 4;
                uint bufferSize = stride * (uint)height;
                byte* pResult = (byte*)NativeMemory.Alloc(bufferSize);

                try
                {
                    byte* pb = bResized is null ? null : (byte*)bResized.GetPixels().ToPointer();
                    byte* pg = gResized is null ? null : (byte*)gResized.GetPixels().ToPointer();
                    byte* pr = rResized is null ? null : (byte*)rResized.GetPixels().ToPointer();
                    byte* pd = pResult;

                    int pixelCount = width * height;
                    for (int i = 0; i < pixelCount; i++)
                    {
                        pd[0] = pb != null ? pb[0] : (byte)255; // Metallic
                        pd[1] = pg != null ? pg[1] : (byte)255; // Roughness
                        pd[2] = pr != null ? pr[2] : (byte)255; // Occlusion
                        pd[3] = 255;

                        if (pb != null) pb += 4;
                        if (pg != null) pg += 4;
                        if (pr != null) pr += 4;
                        pd += 4;
                    }

                    RawTextureFactory.Description desc = new()
                    {
                        Width = (uint)width,
                        Height = (uint)height,
                        IsLinear = isLinear,
                        SrcData = (nint)pResult,
                        SrcRowPitch = stride,
                        SrcDepthPitch = bufferSize,
                    };

                    return RawFactory.Create(desc);
                }
                finally
                {
                    NativeMemory.Free(pResult);
                }
            }
            finally
            {
                if (!ReferenceEquals(bResized, bBitmap)) bResized?.Dispose();
                if (!ReferenceEquals(gResized, gBitmap)) gResized?.Dispose();
                if (!ReferenceEquals(rResized, rBitmap)) rResized?.Dispose();
            }


            static SKBitmap DecodeBitmap(Stream stream)
            {
                using SKCodec codec = SKCodec.Create(stream) ?? throw new InvalidDataException("画像ストリームをデコードできませんでした。");
                SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
                SKBitmap bitmap = new(info);
                SKCodecResult result = codec.GetPixels(info, bitmap.GetPixels());
                if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                {
                    bitmap.Dispose();
                    throw new InvalidDataException($"画像のピクセル展開に失敗しました: {result}");
                }
                return bitmap;
            }

            static SKBitmap ResizeIfNeeded(SKBitmap source, SKImageInfo targetInfo)
            {
                if (source.Width == targetInfo.Width && source.Height == targetInfo.Height) return source;
                return source.Resize(targetInfo, CubicSampling)
                    ?? throw new InvalidOperationException("テクスチャのリサイズに失敗しました。");
            }
        }
    }
}
