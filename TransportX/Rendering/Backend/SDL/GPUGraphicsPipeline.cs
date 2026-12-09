using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public sealed class GPUGraphicsPipeline : IDisposable
    {
        private readonly GPUDevice Device;

        public nint Handle { get; private set; }
        public bool IsDisposed => Handle == nint.Zero;

        public GPUGraphicsPipeline(GPUDevice device, nint handle)
        {
            if (handle == nint.Zero) throw new ArgumentException("グラフィックスパイプラインハンドルが無効です。", nameof(handle));

            Device = device;
            Handle = handle;
        }

        public void Dispose()
        {
            if (Handle == nint.Zero) return;

            SDL3.SDL.ReleaseGPUGraphicsPipeline(Device.Handle, Handle);
            Handle = nint.Zero;
        }
    }
}
