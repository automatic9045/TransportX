using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

using TransportX.Cameras;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class Renderer : IRenderer
    {
        private const int MaxInstanceCount = 65536;
        private const int MaxLightCount = 256;


        protected readonly Platform Platform;
        protected readonly IGraphicsHost GraphicsHost;
        protected readonly IGraphicsClient GraphicsClient;
        protected readonly RendererOptions Options;

        protected readonly RenderResourceSet Resources;
        protected readonly IReadOnlyList<IRenderPass> OffscreenPasses;
        protected readonly IReadOnlyList<IRenderPass> PresentPasses;

        protected readonly SceneCapturePass SceneCapturePass;
        protected readonly PostProcessPass PostProcessPass;

        private RenderTarget? DepthTarget;
        private PostProcessingBuffer? PostProcessingBuffer;

        public float? CenterDepth => PostProcessPass.CenterDepth;

        public Renderer(Platform platform, IGraphicsHost graphicsHost, IGraphicsClient graphicsClient, RendererOptions options)
        {
            Platform = platform;
            GraphicsHost = graphicsHost;
            GraphicsClient = graphicsClient;
            Options = options;

            GPUDevice device = GraphicsHost.Device;
            RenderContext renderContext = new(device, GraphicsClient.SwapchainFormat, GraphicsClient.DepthFormat);

            InstanceBuffer instanceBuffer = new(device, MaxInstanceCount);
            // 本来の実装:
            // LightBuffer lightBuffer = new(device, MaxLightCount);
            LightBuffer lightBuffer = D3D12LightBufferWorkaround.IsRequired(device)
                ? new D3D12LightBufferWorkaround(device, MaxLightCount)
                : new LightBuffer(device, MaxLightCount);

            GPUTexture dummyTexture = CreateDummyTexture(device, SDL.GPUTextureType.TextureType2D, 1);
            GPUTexture dummyCubeTexture = CreateDummyTexture(device, SDL.GPUTextureType.TextureTypeCube, 6);

            GPUSampler linearClampSampler = new(device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
            });

            Resources = new RenderResourceSet()
            {
                Context = renderContext,
                InstanceBuffer = instanceBuffer,
                LightBuffer = lightBuffer,
                DummyTexture = dummyTexture,
                DummyCubeTexture = dummyCubeTexture,
                LinearClampSampler = linearClampSampler,
            };

            OpaquePass opaquePass = new(Resources);
            ShadowPass shadowPass = new(Resources, Options.ShadowOptions);
            IBLPass iblPass = new(Resources);
            PostProcessPass = new PostProcessPass(Resources);
            DebugPass debugPass = new(Resources);

            SceneCapturePass = new SceneCapturePass(Resources);

            OffscreenPasses = [shadowPass, SceneCapturePass, iblPass, opaquePass];
            PresentPasses = [PostProcessPass, debugPass];
        }

        private static unsafe GPUTexture CreateDummyTexture(GPUDevice device, SDL.GPUTextureType type, uint layers)
        {
            GPUTexture texture = new(device, new SDL.GPUTextureCreateInfo()
            {
                Type = type,
                Format = SDL.GPUTextureFormat.R8G8B8A8Unorm,
                Usage = SDL.GPUTextureUsageFlags.Sampler,
                Width = 1,
                Height = 1,
                LayerCountOrDepth = layers,
                NumLevels = 1,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });

            try
            {
                uint byteSize = layers * 4;
                using GPUTransferBuffer transferBuffer = new(device, new SDL.GPUTransferBufferCreateInfo()
                {
                    Usage = SDL.GPUTransferBufferUsage.Upload,
                    Size = byteSize,
                });

                nint mapped = SDL.MapGPUTransferBuffer(device.Handle, transferBuffer.Handle, false);
                try
                {
                    new Span<byte>(mapped.ToPointer(), (int)byteSize).Fill(255);
                }
                finally
                {
                    SDL.UnmapGPUTransferBuffer(device.Handle, transferBuffer.Handle);
                }

                GPUCommandBuffer cmd = new(SDL.AcquireGPUCommandBuffer(device.Handle));
                GPUCopyPass copyPass = new(SDL.BeginGPUCopyPass(cmd.Handle));
                for (uint layer = 0; layer < layers; layer++)
                {
                    SDL.UploadToGPUTexture(
                        copyPass.Handle,
                        new SDL.GPUTextureTransferInfo()
                        {
                            TransferBuffer = transferBuffer.Handle,
                            Offset = layer * 4,
                            PixelsPerRow = 1,
                            RowsPerLayer = 1,
                        },
                        new SDL.GPUTextureRegion()
                        {
                            Texture = texture.Handle,
                            MipLevel = 0,
                            Layer = layer,
                            X = 0,
                            Y = 0,
                            Z = 0,
                            W = 1,
                            H = 1,
                            D = 1,
                        },
                        false);
                }
                SDL.EndGPUCopyPass(copyPass.Handle);
                SDL.SubmitGPUCommandBuffer(cmd.Handle);

                return texture;
            }
            catch
            {
                texture.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            PostProcessingBuffer?.Dispose();
            PostProcessingBuffer = null;

            DepthTarget?.Dispose();
            DepthTarget = null;

            foreach (IRenderPass pass in OffscreenPasses)
            {
                pass.Dispose();
            }
            foreach (IRenderPass pass in PresentPasses)
            {
                pass.Dispose();
            }

            Resources.Dispose();
        }

        public void InitializeComponents(IEnumerable<ISceneCaptureComponent> sceneCaptureComponents)
        {
            SceneCapturePass.InitializeComponents(sceneCaptureComponents);
        }

        public void Render(ICamera camera, WorldBase world, TimeSpan elapsed)
        {
            SizeI size = Platform.Window.Size;
            if (size.Width <= 0 || size.Height <= 0)
            {
                PostProcessingBuffer?.Dispose();
                PostProcessingBuffer = null;
                Resources.Context.PostProcessingBuffer = null;
                return;
            }

            nint cmdHandle = SDL.AcquireGPUCommandBuffer(GraphicsHost.Device.Handle);
            if (cmdHandle == nint.Zero) return;

            GPUCommandBuffer commandBuffer = new(cmdHandle);
            Resources.Context.CommandBuffer = commandBuffer;
            Resources.Context.SwapchainTexture = nint.Zero;
            Resources.Context.SwapchainSize = SizeI.Empty;
            Resources.InstanceBuffer.Reset();

            if (DepthTarget is null || DepthTarget.Size != size)
            {
                DepthTarget?.Dispose();
                DepthTarget = new RenderTarget(GraphicsHost.Device, new SDL.GPUTextureCreateInfo()
                {
                    Type = SDL.GPUTextureType.TextureType2D,
                    Format = GraphicsClient.DepthFormat,
                    Usage = SDL.GPUTextureUsageFlags.DepthStencilTarget,
                    Width = (uint)size.Width,
                    Height = (uint)size.Height,
                    LayerCountOrDepth = 1,
                    NumLevels = 1,
                    SampleCount = SDL.GPUSampleCount.SampleCount1,
                });
            }

            if (PostProcessingBuffer is null || PostProcessingBuffer.Size != size)
            {
                PostProcessingBuffer?.Dispose();
                PostProcessingBuffer = new PostProcessingBuffer(GraphicsHost.Device, size);
            }
            Resources.Context.PostProcessingBuffer = PostProcessingBuffer;

            RenderSurface surface = new()
            {
                ColorTexture = null,
                DepthTexture = DepthTarget.Texture,
                Size = size,
                ColorFormat = GraphicsClient.SwapchainFormat,
                DepthFormat = GraphicsClient.DepthFormat,
            };

            ViewContext viewContext = camera.CreateViewContext(size);

            RenderPassContext context = new()
            {
                Surface = surface,
                Options = Options,
                Camera = camera,
                ViewContext = viewContext,
                Flags = RenderPassFlags.None,
                OutputMode = RenderPassOutputMode.Deferred,
                Purpose = RenderPassPurpose.Main,
                ViewportSize = size,
                Elapsed = elapsed,
            };

            for (int i = 0; i < OffscreenPasses.Count; i++)
            {
                OffscreenPasses[i].Execute(context, world);
            }

            if (SDL.WaitAndAcquireGPUSwapchainTexture(commandBuffer.Handle, GraphicsClient.Window.Handle, out nint swapchainTexture, out uint width, out uint height)
                && swapchainTexture != nint.Zero && 0 < width && 0 < height)
            {
                Resources.Context.SwapchainTexture = swapchainTexture;
                Resources.Context.SwapchainSize = new SizeI((int)width, (int)height);

                for (int i = 0; i < PresentPasses.Count; i++)
                {
                    PresentPasses[i].Execute(context, world);
                }
            }

            if (PostProcessPass.HasPendingReadback)
            {
                nint fenceHandle = SDL.SubmitGPUCommandBufferAndAcquireFence(commandBuffer.Handle);
                if (fenceHandle != nint.Zero)
                {
                    PostProcessPass.SetReadbackFence(new GPUFence(GraphicsHost.Device, fenceHandle));
                }
            }
            else
            {
                SDL.SubmitGPUCommandBuffer(commandBuffer.Handle);
            }
        }
    }
}
