using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class GraphicsHost : IGraphicsHost
    {
        private static readonly bool IsDebug = false;

        static GraphicsHost()
        {
#if DEBUG
            IsDebug = true;
#endif
        }


        public GPUDevice Device { get; }

        public event EventHandler? Disposing;

        public GraphicsHost()
        {
            if (!ShaderCross.Init())
            {
                throw new InvalidOperationException($"SDL_shadercross の初期化に失敗しました: {SDL3.SDL.GetError()}");
            }

            SDL3.SDL.GPUShaderFormat shaderFormats =
                SDL3.SDL.GPUShaderFormat.SPIRV |
                SDL3.SDL.GPUShaderFormat.DXIL |
                SDL3.SDL.GPUShaderFormat.MSL;

            nint deviceHandle = SDL3.SDL.CreateGPUDevice(shaderFormats, IsDebug, null);
            if (deviceHandle == nint.Zero)
            {
                ShaderCross.Quit();
                throw new InvalidOperationException($"GPU デバイスの作成に失敗しました: {SDL3.SDL.GetError()}");
            }

            Device = new GPUDevice(deviceHandle);
        }

        public void Dispose()
        {
            Disposing?.Invoke(this, EventArgs.Empty);

            SDL3.SDL.WaitForGPUIdle(Device.Handle);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            SDL3.SDL.DestroyGPUDevice(Device.Handle);
            ShaderCross.Quit();
        }
    }
}
