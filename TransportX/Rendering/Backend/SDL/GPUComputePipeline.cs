using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public sealed class GPUComputePipeline : IDisposable
    {
        private readonly GPUDevice Device;

        public nint Handle { get; private set; }
        public bool IsDisposed => Handle == nint.Zero;

        public GPUComputePipeline(GPUDevice device, nint handle)
        {
            if (handle == nint.Zero) throw new ArgumentException("コンピュートパイプラインハンドルが無効です。", nameof(handle));

            Device = device;
            Handle = handle;
        }

        public void Dispose()
        {
            if (Handle == nint.Zero) return;

            SDL3.SDL.ReleaseGPUComputePipeline(Device.Handle, Handle);
            Handle = nint.Zero;
        }
    }
}
