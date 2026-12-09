using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend
{
    public class GraphicsClient : IGraphicsClient
    {
        private readonly IGraphicsHost GraphicsHost;

        public IWindow Window { get; }
        public SDL3.SDL.GPUTextureFormat SwapchainFormat { get; }
        public SDL3.SDL.GPUTextureFormat DepthFormat { get; }

        public GraphicsClient(IGraphicsHost graphicsHost, IWindow window)
        {
            GraphicsHost = graphicsHost;
            Window = window;

            if (!SDL3.SDL.ClaimWindowForGPUDevice(GraphicsHost.Device.Handle, Window.Handle))
            {
                throw new InvalidOperationException($"GPU デバイスへのウィンドウ関連付けに失敗しました: {SDL3.SDL.GetError()}");
            }

            SDL3.SDL.SetGPUAllowedFramesInFlight(GraphicsHost.Device.Handle, 3);

            SDL3.SDL.GPUSwapchainComposition composition =
                SDL3.SDL.WindowSupportsGPUSwapchainComposition(GraphicsHost.Device.Handle, Window.Handle, SDL3.SDL.GPUSwapchainComposition.SDRLinear)
                    ? SDL3.SDL.GPUSwapchainComposition.SDRLinear
                    : SDL3.SDL.GPUSwapchainComposition.SDR;

            if (!SDL3.SDL.SetGPUSwapchainParameters(GraphicsHost.Device.Handle, Window.Handle, composition, SDL3.SDL.GPUPresentMode.VSync))
            {
                SDL3.SDL.ReleaseWindowFromGPUDevice(GraphicsHost.Device.Handle, Window.Handle);
                throw new InvalidOperationException($"スワップチェーンパラメータの設定に失敗しました: {SDL3.SDL.GetError()}");
            }

            SwapchainFormat = SDL3.SDL.GetGPUSwapchainTextureFormat(GraphicsHost.Device.Handle, Window.Handle);
            DepthFormat = SDL3.SDL.GPUTextureSupportsFormat(
                GraphicsHost.Device.Handle,
                SDL3.SDL.GPUTextureFormat.D32FloatS8Uint,
                SDL3.SDL.GPUTextureType.TextureType2D,
                SDL3.SDL.GPUTextureUsageFlags.DepthStencilTarget)
                    ? SDL3.SDL.GPUTextureFormat.D32FloatS8Uint
                    : SDL3.SDL.GPUTextureFormat.D24UnormS8Uint;
        }

        public void Dispose()
        {
            SDL3.SDL.WaitForGPUIdle(GraphicsHost.Device.Handle);
            SDL3.SDL.ReleaseWindowFromGPUDevice(GraphicsHost.Device.Handle, Window.Handle);
        }
    }
}
