using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    internal static class ShaderFactory
    {
        private static readonly Assembly Assembly = Assembly.GetExecutingAssembly();

        public static Stream? GetShaderStream(string name)
        {
            return Assembly.GetManifestResourceStream(typeof(ShaderFactory), $"Shaders.{name}");
        }

        private static string ReadShaderSource(string fileName)
        {
            using Stream stream = GetShaderStream(fileName)
                ?? throw new FileNotFoundException($"埋め込みシェーダー '{fileName}' が見つかりませんでした。");
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }

        public static GPUShader CreateGraphicsShader(GPUDevice device, string fileName, string entryPoint, ShaderCross.ShaderStage stage)
        {
            string source = ReadShaderSource(fileName);
            return CreateGraphicsShaderFromSource(device, source, entryPoint, stage, fileName);
        }

        public static unsafe GPUShader CreateGraphicsShaderFromSource(GPUDevice device, string source, string entryPoint, ShaderCross.ShaderStage stage, string name = "<inline>")
        {
            nint pSource = Marshal.StringToCoTaskMemUTF8(source);
            nint pEntry = Marshal.StringToCoTaskMemUTF8(entryPoint);
            nint pSpirv = nint.Zero;
            nint pMetadata = nint.Zero;

            try
            {
                ShaderCross.HLSLInfo hlslInfo = new()
                {
                    Source = pSource,
                    Entrypoint = pEntry,
                    IncludeDir = nint.Zero,
                    Defines = nint.Zero,
                    ShaderStage = stage,
                    Props = 0,
                };

                pSpirv = ShaderCross.CompileSPIRVFromHLSL(ref hlslInfo, out nuint spirvSize);
                if (pSpirv == nint.Zero || spirvSize == 0)
                {
                    throw new InvalidOperationException($"シェーダー '{name}' の SPIR-V コンパイルに失敗しました: {SDL.GetError()}");
                }

                pMetadata = ShaderCross.ReflectGraphicsSPIRV(pSpirv, spirvSize, 0);
                if (pMetadata == nint.Zero)
                {
                    throw new InvalidOperationException($"シェーダー '{name}' のリフレクションに失敗しました: {SDL.GetError()}");
                }

                ShaderCross.GraphicsShaderMetadata metadata = Unsafe.Read<ShaderCross.GraphicsShaderMetadata>(pMetadata.ToPointer());
                ShaderCross.SPIRVInfo spirvInfo = new()
                {
                    ByteCode = pSpirv,
                    ByteCodeSize = spirvSize,
                    Entrypoint = pEntry,
                    ShaderStage = stage,
                    Props = 0,
                };

                ShaderCross.GraphicsShaderResourceInfo resourceInfo = metadata.ResourceInfo;
                nint shaderHandle = ShaderCross.CompileGraphicsShaderFromSPIRV(device.Handle, ref spirvInfo, ref resourceInfo, 0);
                if (shaderHandle == nint.Zero)
                {
                    throw new InvalidOperationException($"シェーダー '{name}' の GPU シェーダー作成に失敗しました: {SDL.GetError()}");
                }

                return new GPUShader(device, shaderHandle);
            }
            finally
            {
                if (pMetadata != nint.Zero) SDL.Free(pMetadata);
                if (pSpirv != nint.Zero) SDL.Free(pSpirv);
                Marshal.FreeCoTaskMem(pEntry);
                Marshal.FreeCoTaskMem(pSource);
            }
        }

        public static unsafe GPUComputePipeline CreateComputePipeline(GPUDevice device, string fileName, string entryPoint)
        {
            string source = ReadShaderSource(fileName);

            nint pSource = Marshal.StringToCoTaskMemUTF8(source);
            nint pEntry = Marshal.StringToCoTaskMemUTF8(entryPoint);
            nint pSpirv = nint.Zero;
            nint pMetadata = nint.Zero;

            try
            {
                ShaderCross.HLSLInfo hlslInfo = new()
                {
                    Source = pSource,
                    Entrypoint = pEntry,
                    IncludeDir = nint.Zero,
                    Defines = nint.Zero,
                    ShaderStage = ShaderCross.ShaderStage.Compute,
                    Props = 0,
                };

                pSpirv = ShaderCross.CompileSPIRVFromHLSL(ref hlslInfo, out nuint spirvSize);
                if (pSpirv == nint.Zero || spirvSize == 0)
                {
                    throw new InvalidOperationException($"コンピュートシェーダー '{fileName}' の SPIR-V コンパイルに失敗しました: {SDL.GetError()}");
                }

                pMetadata = ShaderCross.ReflectComputeSPIRV(pSpirv, spirvSize, 0);
                if (pMetadata == nint.Zero)
                {
                    throw new InvalidOperationException($"コンピュートシェーダー '{fileName}' のリフレクションに失敗しました: {SDL.GetError()}");
                }

                ShaderCross.ComputePipelineMetadata metadata = Unsafe.Read<ShaderCross.ComputePipelineMetadata>(pMetadata.ToPointer());
                ShaderCross.SPIRVInfo spirvInfo = new()
                {
                    ByteCode = pSpirv,
                    ByteCodeSize = spirvSize,
                    Entrypoint = pEntry,
                    ShaderStage = ShaderCross.ShaderStage.Compute,
                    Props = 0,
                };

                nint pipelineHandle = ShaderCross.CompileComputePipelineFromSPIRV(device.Handle, in spirvInfo, in metadata, 0);
                if (pipelineHandle == nint.Zero)
                {
                    throw new InvalidOperationException($"コンピュートシェーダー '{fileName}' のパイプライン作成に失敗しました: {SDL.GetError()}");
                }

                return new GPUComputePipeline(device, pipelineHandle);
            }
            finally
            {
                if (pMetadata != nint.Zero) SDL.Free(pMetadata);
                if (pSpirv != nint.Zero) SDL.Free(pSpirv);
                Marshal.FreeCoTaskMem(pEntry);
                Marshal.FreeCoTaskMem(pSource);
            }
        }
    }
}
