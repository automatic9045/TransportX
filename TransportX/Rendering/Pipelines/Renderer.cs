using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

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


        private readonly IReadOnlyList<IDisposable> OwnedPasses;
        private readonly SceneCapturePass SceneCapturePass;
        private readonly PostProcessPass PostProcessPass;

        protected readonly Platform Platform;
        protected readonly IGraphicsHost GraphicsHost;
        protected readonly IGraphicsClient GraphicsClient;
        protected readonly RendererOptions Options;

        protected readonly RenderResourceSet Resources;
        protected readonly FramePipeline FramePipeline;
        protected readonly ViewPipeline ViewPipeline;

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

            ViewPipeline = new ViewPipeline();

            Resources = new RenderResourceSet()
            {
                Context = renderContext,
                ViewPipeline = ViewPipeline,
                InstanceBuffer = instanceBuffer,
                LightBuffer = lightBuffer,
                DummyTexture = dummyTexture,
                DummyCubeTexture = dummyCubeTexture,
                LinearClampSampler = linearClampSampler,
            };

            BackgroundModelsPass backgroundModelsPass = new(Resources);
            OpaquePass opaquePass = new(Resources);
            ViewPipeline.Add(StandardPassOrder.View.Background, backgroundModelsPass);
            ViewPipeline.Add(StandardPassOrder.View.Opaque, opaquePass);

            ShadowPass shadowPass = new(Resources, Options.ShadowOptions);
            SceneCapturePass = new SceneCapturePass(Resources);
            IBLPass iblPass = new(Resources);
            ScenePass scenePass = new(Resources);
            PostProcessPass = new PostProcessPass(Resources);
            DebugPass debugPass = new(Resources);

            FramePipeline = new FramePipeline();
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.Shadow, shadowPass);
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.SceneCapture, SceneCapturePass);
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.IBL, iblPass);
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.Scene, scenePass);
            FramePipeline.Add(RenderPhase.Present, StandardPassOrder.Frame.Present.PostProcess, PostProcessPass);
            FramePipeline.Add(RenderPhase.Present, StandardPassOrder.Frame.Present.Overlay, debugPass);

            OwnedPasses = [
                shadowPass,
                SceneCapturePass,
                iblPass,
                scenePass,
                PostProcessPass,
                debugPass,
                backgroundModelsPass,
                opaquePass,
            ];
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

            for (int i = 0; i < OwnedPasses.Count; i++)
            {
                OwnedPasses[i].Dispose();
            }

            Resources.Dispose();
        }

        public void InitializeComponents(IEnumerable<ISceneCaptureComponent> sceneCaptureComponents)
        {
            SceneCapturePass.InitializeComponents(sceneCaptureComponents);
        }

        public void Render(ICamera camera, WorldBase world, TimeSpan elapsed)
        {
            Size size = Platform.Window.Size;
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
            Resources.Context.SwapchainSize = Size.Empty;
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
                Size = size,
                ColorTexture = null,
                ColorFormat = GraphicsClient.SwapchainFormat,
                DepthTexture = DepthTarget.Texture,
                DepthFormat = GraphicsClient.DepthFormat,
            };

            ViewContext viewContext = camera.CreateViewContext(size);

            FramePassContext context = new()
            {
                Surface = surface,
                Camera = camera,
                ViewContext = viewContext,
                Options = Options,
                Elapsed = elapsed,
            };

            FramePipeline.Execute(RenderPhase.Offscreen, context, world);

            if (SDL.WaitAndAcquireGPUSwapchainTexture(commandBuffer.Handle, GraphicsClient.Window.Handle, out nint swapchainTexture, out uint width, out uint height)
                && swapchainTexture != nint.Zero && 0 < width && 0 < height)
            {
                Resources.Context.SwapchainTexture = swapchainTexture;
                Resources.Context.SwapchainSize = new Size((int)width, (int)height);

                FramePipeline.Execute(RenderPhase.Present, context, world);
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
