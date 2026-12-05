using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D11;

using TransportX.Diagnostics;
using TransportX.Rendering.Importing;

namespace TransportX.Rendering
{
    public class TextureFactory
    {
        private static readonly IReadOnlyDictionary<string, EmbeddedTexture> EmptyEmbeddedTextureMap = new Dictionary<string, EmbeddedTexture>();

        internal RawTextureFactory RawFactory { get; }
        internal SkiaTextureFactory SkiaFactory { get; }
        internal DDSTextureFactory DDSFactory { get; }

        public TextureFactory(ID3D11DeviceContext context)
        {
            RawFactory = new RawTextureFactory(context);
            SkiaFactory = new SkiaTextureFactory(context);
            DDSFactory = new DDSTextureFactory(context.Device);
        }

        public ID3D11ShaderResourceView CreateFromFile(string filePath, bool isLinear, IErrorCollector errorCollector)
        {
            string extension = Path.GetExtension(filePath).ToLowerInvariant();
            ID3D11ShaderResourceView shaderResourceView = extension switch
            {
                ".dds" => DDSFactory.CreateFromFile(filePath),
                _ => SkiaFactory.CreateFromFile(filePath, isLinear, errorCollector),
            };
            return shaderResourceView;
        }

        internal ID3D11ShaderResourceView CreateFromMemory(EmbeddedTexture embeddedTexture, bool isLinear, IErrorCollector errorCollector)
        {
            switch (embeddedTexture.Format)
            {
                case TextureFormat.Uncompressed:
                    unsafe
                    {
                        RawTextureFactory.ReportIfNpot(embeddedTexture.Width, embeddedTexture.Height, errorCollector);

                        using MemoryHandle handle = embeddedTexture.Data.Pin();
                        RawTextureFactory.Description desc = new()
                        {
                            Width = (uint)embeddedTexture.Width,
                            Height = (uint)embeddedTexture.Height,
                            IsLinear = isLinear,
                            SrcData = (nint)handle.Pointer,
                            SrcRowPitch = (uint)embeddedTexture.Width * 4,
                            SrcDepthPitch = 0,
                        };

                        return RawFactory.Create(desc);
                    }

                case TextureFormat.Skia:
                    return SkiaFactory.CreateFromMemory(embeddedTexture.Data.Span, isLinear, errorCollector);

                case TextureFormat.DDS:
                    return DDSFactory.CreateFromMemory(embeddedTexture.Data.Span);

                default:
                    throw new NotSupportedException();
            }
        }

        internal ID3D11ShaderResourceView? CreateMergedFromReferences(TextureReference? rRef, TextureReference? gRef, TextureReference? bRef,
            string baseDirectory, IReadOnlyDictionary<string, EmbeddedTexture> embeddedTextures, bool isLinear, IErrorCollector errorCollector)
        {
            if (!rRef.HasValue && !gRef.HasValue && !bRef.HasValue) return null;

            Stream? rStream = null;
            Stream? gStream = null;
            Stream? bStream = null;

            try
            {
                if (rRef.HasValue) rStream = OpenReferenceStream(rRef.Value);
                if (gRef.HasValue) gStream = OpenReferenceStream(gRef.Value);
                if (bRef.HasValue) bStream = OpenReferenceStream(bRef.Value);

                if (rStream is null && gStream is null && bStream is null)
                {
                    return null;
                }

                return SkiaFactory.CreateFromMerged(rStream, gStream, bStream, isLinear, errorCollector);
            }
            finally
            {
                rStream?.Dispose();
                gStream?.Dispose();
                bStream?.Dispose();
            }


            Stream? OpenReferenceStream(TextureReference textureRef)
            {
                if (textureRef.Type == TextureReference.TextureType.File)
                {
                    string path = Path.Combine(baseDirectory, textureRef.Key);

                    string extension = Path.GetExtension(textureRef.Key).ToLowerInvariant();
                    switch (extension)
                    {
                        case ".dds":
                        case ".tga":
                        case ".ktx":
                        case ".ktx2":
                            Error error = new(ErrorLevel.Error, $"{extension} 形式のテクスチャ '{path}' は 3 テクスチャの合成に使用できません。" +
                                "テクスチャの合成は一般的な画像形式のみ対応しています。", null);
                            errorCollector.Report(error);
                            return null;
                    }

                    return File.OpenRead(path);
                }
                else if (textureRef.Type == TextureReference.TextureType.Embedded)
                {
                    if (embeddedTextures.TryGetValue(textureRef.Key, out EmbeddedTexture embeddedTexture))
                    {
                        if (embeddedTexture.Format != TextureFormat.Skia)
                        {
                            Error error = new(ErrorLevel.Error, $"{embeddedTexture.Format} 形式のテクスチャ '{textureRef.Key}' は 3 テクスチャの合成に使用できません。" +
                                "テクスチャの合成は一般的な画像形式のみ対応しています。", null);
                            errorCollector.Report(error);
                            return null;
                        }

                        return new MemoryStream(embeddedTexture.Data.ToArray(), writable: false);
                    }
                }

                return null;
            }
        }

        public ID3D11ShaderResourceView? CreateMergedFromFiles(string? rFilePath, string? gFilePath, string? bFilePath, bool isLinear, IErrorCollector errorCollector)
        {
            if (rFilePath is null && gFilePath is null && bFilePath is null) return null;
            if (rFilePath is not null && rFilePath == gFilePath && gFilePath == bFilePath) return CreateFromFile(bFilePath, isLinear, errorCollector);

            TextureReference? rRef = rFilePath is null ? null : new(TextureReference.TextureType.File, rFilePath);
            TextureReference? gRef = gFilePath is null ? null : new(TextureReference.TextureType.File, gFilePath);
            TextureReference? bRef = bFilePath is null ? null : new(TextureReference.TextureType.File, bFilePath);

            return CreateMergedFromReferences(rRef, gRef, bRef, string.Empty, EmptyEmbeddedTextureMap, isLinear, errorCollector);
        }
    }
}
