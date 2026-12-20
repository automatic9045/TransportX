using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    public class RenderContext
    {
        private readonly FrameFenceTracker FenceTracker;

        public GPUDevice Device { get; }
        public SDL.GPUTextureFormat SwapchainFormat { get; }
        public SDL.GPUTextureFormat DepthFormat { get; }

        public GPUCommandBuffer CommandBuffer { get; set; }
        public GPUSwapchainTexture SwapchainTexture { get; set; }
        public Size SwapchainSize { get; set; }
        public ShadowBindings Shadow { get; set; }
        public IBLBindings IBL { get; set; }
        public PostProcessingBuffer? PostProcessingBuffer { get; set; }
        public float? CenterDepth { get; set; }

        public RenderContext(GPUDevice device, SDL.GPUTextureFormat swapchainFormat, SDL.GPUTextureFormat depthFormat, FrameFenceTracker fenceTracker)
        {
            Device = device;
            SwapchainFormat = swapchainFormat;
            DepthFormat = depthFormat;
            FenceTracker = fenceTracker;
        }

        public FrameFence RequestSubmitFence() => FenceTracker.Request();


        public readonly struct ShadowBindings
        {
            public CSMSamplingConstants Constants { get; init; }
            public GPUTexture? MapTexture { get; init; }
            public GPUSampler? ComparisonSampler { get; init; }
        }

        public readonly struct IBLBindings
        {
            public GPUTexture? EnvironmentTexture { get; init; }
            public GPUTexture? BrdfLutTexture { get; init; }
            public GPUTexture? IrradianceTexture { get; init; }
            public GPUSampler? TextureSampler { get; init; }
            public GPUSampler? BrdfSampler { get; init; }
        }
    }
}
