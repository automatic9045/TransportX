using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Rendering.Importing;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class IBLPass : IFramePass
    {
        private const int EnvironmentResolution = 128;
        private const int IrradianceResolution = 32;
        private const int PrefilterMipLevels = 5;


        protected readonly RenderResourceSet Resources;

        protected readonly GPUSampler TextureSampler;
        protected readonly GPUSampler BrdfSampler;
        protected readonly RenderTarget CubeTexture;
        protected readonly GPUTexture BrdfLutTexture;

        private readonly GPUComputePipeline IrradiancePipeline;
        private readonly GPUComputePipeline PrefilterEnvPipeline;

        private readonly GPUTexture IrradianceTexture;
        private readonly GPUTexture PrefilteredTexture;

        public bool IsGenerated { get; private set; } = false;

        public IBLPass(RenderResourceSet resources)
        {
            Resources = resources;
            GPUDevice device = Resources.Context.Device;

            IrradiancePipeline = ShaderFactory.CreateComputePipeline(device, "IBL.IrradianceCS.hlsl", "main");
            PrefilterEnvPipeline = ShaderFactory.CreateComputePipeline(device, "IBL.PrefilterEnvCS.hlsl", "main");

            TextureSampler = new GPUSampler(device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.Repeat,
                AddressModeV = SDL.GPUSamplerAddressMode.Repeat,
                AddressModeW = SDL.GPUSamplerAddressMode.Repeat,
                MaxAnisotropy = 16,
                MinLod = 0,
                MaxLod = float.MaxValue,
                EnableAnisotropy = true,
            });

            BrdfSampler = new GPUSampler(device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
                MinLod = 0,
                MaxLod = float.MaxValue,
            });

            uint cubeMipLevels = uint.Log2(EnvironmentResolution) + 1;
            CubeTexture = new RenderTarget(device, new SDL.GPUTextureCreateInfo()
            {
                Type = SDL.GPUTextureType.TextureTypeCube,
                Format = SDL.GPUTextureFormat.R16G16B16A16Float,
                Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
                Width = EnvironmentResolution,
                Height = EnvironmentResolution,
                LayerCountOrDepth = 6,
                NumLevels = cubeMipLevels,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });

            IrradianceTexture = new GPUTexture(device, new SDL.GPUTextureCreateInfo()
            {
                Type = SDL.GPUTextureType.TextureTypeCube,
                Format = SDL.GPUTextureFormat.R16G16B16A16Float,
                Usage = SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ComputeStorageWrite,
                Width = IrradianceResolution,
                Height = IrradianceResolution,
                LayerCountOrDepth = 6,
                NumLevels = 1,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });

            PrefilteredTexture = new GPUTexture(device, new SDL.GPUTextureCreateInfo()
            {
                Type = SDL.GPUTextureType.TextureTypeCube,
                Format = SDL.GPUTextureFormat.R16G16B16A16Float,
                Usage = SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ComputeStorageWrite,
                Width = EnvironmentResolution,
                Height = EnvironmentResolution,
                LayerCountOrDepth = 6,
                NumLevels = PrefilterMipLevels,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });

            using Stream brdfLutStream = ShaderFactory.GetShaderStream("Brdf.dds")!;
            byte[] brdfLutData = new byte[brdfLutStream.Length];
            brdfLutStream.ReadExactly(brdfLutData);
            BrdfLutTexture = new DDSTextureFactory(device).CreateFromMemory(brdfLutData);
        }

        public void Dispose()
        {
            TextureSampler.Dispose();
            BrdfSampler.Dispose();
            CubeTexture.Dispose();
            BrdfLutTexture.Dispose();

            IrradiancePipeline.Dispose();
            PrefilterEnvPipeline.Dispose();
            IrradianceTexture.Dispose();
            PrefilteredTexture.Dispose();
        }

        public void Invalidate()
        {
            IsGenerated = false;
        }

        public void Execute(in FramePassContext context, WorldBase world)
        {
            if (!IsGenerated)
            {
                Generate(context, world);
            }
            Bind();
        }

        private unsafe void Generate(in FramePassContext context, WorldBase world)
        {
            GPUDevice device = Resources.Context.Device;

            GPUCommandBuffer originalCommandBuffer = Resources.Context.CommandBuffer;
            RenderContext.IBLBindings originalIBL = Resources.Context.IBL;

            // バグ https://github.com/libsdl-org/SDL/issues/16369 を回避するための暫定的な実装です。
            // D3D12 でメイン描画と同じコマンドバッファを使うとサンプラーヒープの消費位置が 8 の倍数からズレ、
            // 後続の OpaquePass でヒープ境界オーバーフロー（アクセス違反）が発生するため、独立したコマンドバッファで実行します。
            // GPUCommandBuffer commandBuffer = Resources.Context.CommandBuffer;
            GPUCommandBuffer dedicatedCommandBuffer = new(D3D12LightBufferWorkaround.IsRequired(device) ? SDL.AcquireGPUCommandBuffer(device.Handle) : nint.Zero);
            GPUCommandBuffer commandBuffer = dedicatedCommandBuffer.IsNull ? originalCommandBuffer : dedicatedCommandBuffer;

            Resources.Context.CommandBuffer = commandBuffer;
            Resources.Context.IBL = default;
            try
            {
                WorldPose cameraWorldPose = context.Camera.WorldPose;
                Vector3 cameraPosition = cameraWorldPose.Pose.Position;
                Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(float.Pi / 2, 1, 0.1f, 1000);
                Size faceSize = new(EnvironmentResolution, EnvironmentResolution);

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
                    Matrix4x4 view = Matrix4x4.CreateLookAtLeftHanded(cameraPosition, targets[i], ups[i]);

                    ViewContext viewContext = new()
                    {
                        View = view,
                        Projection = projection,
                        WorldPose = cameraWorldPose,
                    };

                    RenderSurface faceSurface = new()
                    {
                        Size = faceSize,
                        ColorTexture = CubeTexture.Texture,
                        ColorFormat = SDL.GPUTextureFormat.R16G16B16A16Float,
                        ColorLayerOrDepthPlane = (uint)i,
                        DepthTexture = null,
                    };

                    ViewPassContext faceContext = new()
                    {
                        Surface = faceSurface,
                        OutputMode = RenderPassOutputMode.Forward,
                        ColorLoadOperation = SDL.GPULoadOp.Clear,
                        ViewContext = viewContext,
                        Purpose = RenderPassPurpose.IBL,
                        Flags = RenderPassFlags.DisableShadows,
                        Options = context.Options,
                    };

                    Resources.ViewPipeline.Execute(faceContext, world, maxOrder: StandardPassOrder.View.Opaque - 1);
                }

                SDL.GenerateMipmapsForGPUTexture(commandBuffer.Handle, CubeTexture.Texture.Handle);

                SDL.GPUTextureSamplerBinding environmentSamplerBinding = new()
                {
                    Texture = CubeTexture.Texture.Handle,
                    Sampler = BrdfSampler.Handle,
                };

                // Diffuse Irradiance CubeMap
                for (uint face = 0; face < 6; face++)
                {
                    SDL.GPUStorageTextureReadWriteBinding outputBinding = new()
                    {
                        Texture = IrradianceTexture.Handle,
                        MipLevel = 0,
                        Layer = face,
                        Cycle = 0,
                    };
                    GPUComputePass computePass = new(SDL.BeginGPUComputePass(commandBuffer.Handle, [outputBinding], 1, [], 0));
                    SDL.BindGPUComputePipeline(computePass.Handle, IrradiancePipeline.Handle);
                    SDL.BindGPUComputeSamplers(computePass.Handle, ShaderSlots.EnvironmentTexture, [environmentSamplerBinding], 1);

                    IrradianceConstants irradianceConstants = new()
                    {
                        Face = face,
                    };
                    SDL.PushGPUComputeUniformData(commandBuffer.Handle, ShaderSlots.Constants, (nint)(&irradianceConstants), (uint)sizeof(IrradianceConstants));

                    SDL.DispatchGPUCompute(computePass.Handle, IrradianceResolution / 8, IrradianceResolution / 8, 1);
                    SDL.EndGPUComputePass(computePass.Handle);
                }

                // Specular Prefiltered CubeMap
                for (int mip = 0; mip < PrefilterMipLevels; mip++)
                {
                    uint mipSize = (uint)(EnvironmentResolution >> mip);
                    uint groups = (mipSize + 7) / 8;
                    float roughness = (float)mip / (PrefilterMipLevels - 1);

                    for (uint face = 0; face < 6; face++)
                    {
                        SDL.GPUStorageTextureReadWriteBinding outputBinding = new()
                        {
                            Texture = PrefilteredTexture.Handle,
                            MipLevel = (uint)mip,
                            Layer = face,
                            Cycle = 0,
                        };
                        GPUComputePass computePass = new(SDL.BeginGPUComputePass(commandBuffer.Handle, [outputBinding], 1, [], 0));
                        SDL.BindGPUComputePipeline(computePass.Handle, PrefilterEnvPipeline.Handle);
                        SDL.BindGPUComputeSamplers(computePass.Handle, ShaderSlots.EnvironmentTexture, [environmentSamplerBinding], 1);

                        PrefilterConstants prefilterConstants = new()
                        {
                            Roughness = roughness,
                            SourceResolution = EnvironmentResolution,
                            Face = face,
                        };
                        SDL.PushGPUComputeUniformData(commandBuffer.Handle, ShaderSlots.Constants, (nint)(&prefilterConstants), (uint)sizeof(PrefilterConstants));

                        SDL.DispatchGPUCompute(computePass.Handle, groups, groups, 1);
                        SDL.EndGPUComputePass(computePass.Handle);
                    }
                }

                if (!dedicatedCommandBuffer.IsNull)
                {
                    SDL.SubmitGPUCommandBuffer(commandBuffer.Handle);
                }

                IsGenerated = true;
            }
            finally
            {
                Resources.Context.CommandBuffer = originalCommandBuffer;
                Resources.Context.IBL = originalIBL;
            }
        }

        private void Bind()
        {
            Resources.Context.IBL = new RenderContext.IBLBindings()
            {
                EnvironmentTexture = PrefilteredTexture,
                BrdfLutTexture = BrdfLutTexture,
                IrradianceTexture = IrradianceTexture,
                TextureSampler = TextureSampler,
                BrdfSampler = BrdfSampler,
            };
        }


        [StructLayout(LayoutKind.Sequential)]
        private struct IrradianceConstants
        {
            public uint Face;
            public uint Padding1;
            public uint Padding2;
            public uint Padding3;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PrefilterConstants
        {
            public float Roughness;
            public float SourceResolution;
            public uint Face;
            public uint Padding;
        }

        private static class ShaderSlots
        {
            public const uint EnvironmentTexture = 0;
            public const uint Sampler = 0;
            public const uint Output = 0;
            public const uint Constants = 0;
        }
    }
}
