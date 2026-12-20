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
    public class Renderer : IPipelineRenderer
    {
        private const int MaxInstanceCount = 65536;
        private const int MaxLightCount = 256;


        private readonly IReadOnlyList<IDisposable> StandardPasses;
        private readonly FrameFenceTracker FenceTracker;

        protected readonly Platform Platform;
        protected readonly IGraphicsHost GraphicsHost;
        protected readonly IGraphicsClient GraphicsClient;
        protected readonly RendererOptions Options;

        private RenderTarget? DepthTarget;
        private PostProcessingBuffer? PostProcessingBuffer;

        public RenderResourceSet Resources { get; }
        public FramePipeline FramePipeline { get; }
        public ViewPipeline ViewPipeline { get; }
        public float? CenterDepth => Resources.Context.CenterDepth;

        public Renderer(Platform platform, IGraphicsHost graphicsHost, IGraphicsClient graphicsClient, RendererOptions options)
        {
            Platform = platform;
            GraphicsHost = graphicsHost;
            GraphicsClient = graphicsClient;
            Options = options;

            GPUDevice device = GraphicsHost.Device;
            FenceTracker = new FrameFenceTracker(device);
            RenderContext renderContext = new(device, GraphicsClient.SwapchainFormat, GraphicsClient.DepthFormat, FenceTracker);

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
            IBLPass iblPass = new(Resources);
            ScenePass scenePass = new(Resources);
            PostProcessPass postProcessPass = new(Resources);
            DebugPass debugPass = new(Resources);

            FramePipeline = new FramePipeline();
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.Shadow, shadowPass);
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.IBL, iblPass);
            FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.Scene, scenePass);
            FramePipeline.Add(RenderPhase.Present, StandardPassOrder.Frame.Present.PostProcess, postProcessPass);
            FramePipeline.Add(RenderPhase.Present, StandardPassOrder.Frame.Present.Overlay, debugPass);

            StandardPasses = [
                shadowPass,
                iblPass,
                scenePass,
                postProcessPass,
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
            FenceTracker.Dispose();

            PostProcessingBuffer?.Dispose();
            PostProcessingBuffer = null;

            DepthTarget?.Dispose();
            DepthTarget = null;

            for (int i = 0; i < StandardPasses.Count; i++)
            {
                StandardPasses[i].Dispose();
            }

            Resources.Dispose();
        }

        public void Render(ICamera camera, WorldBase world, TimeSpan elapsed)
        {
            FenceTracker.BeginFrame();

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
            Resources.Context.SwapchainTexture = default;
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

            if (SDL.WaitAndAcquireGPUSwapchainTexture(commandBuffer.Handle, GraphicsClient.Window.Handle, out nint swapchainTextureHandle, out uint width, out uint height)
                && swapchainTextureHandle != nint.Zero && 0 < width && 0 < height)
            {
                Resources.Context.SwapchainTexture = new GPUSwapchainTexture(swapchainTextureHandle);
                Resources.Context.SwapchainSize = new Size((int)width, (int)height);

                FramePipeline.Execute(RenderPhase.Present, context, world);
            }

            FenceTracker.Submit(commandBuffer);
        }
    }
}
