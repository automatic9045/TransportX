using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public sealed class GPUShader : IDisposable
    {
        private readonly GPUDevice Device;

        public nint Handle { get; private set; }
        public bool IsDisposed => Handle == nint.Zero;

        public GPUShader(GPUDevice device, nint handle)
        {
            if (handle == nint.Zero) throw new ArgumentException("シェーダハンドルが無効です。", nameof(handle));

            Device = device;
            Handle = handle;
        }

        public void Dispose()
        {
            if (Handle == nint.Zero) return;

            SDL3.SDL.ReleaseGPUShader(Device.Handle, Handle);
            Handle = nint.Zero;
        }
    }
}
