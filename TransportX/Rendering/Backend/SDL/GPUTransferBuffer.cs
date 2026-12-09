using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public sealed class GPUTransferBuffer : IDisposable
    {
        private readonly GPUDevice Device;

        public nint Handle { get; private set; }
        public bool IsDisposed => Handle == nint.Zero;

        public GPUTransferBuffer(GPUDevice device, nint handle)
        {
            if (handle == nint.Zero) throw new ArgumentException("転送バッファハンドルが無効です。", nameof(handle));

            Device = device;
            Handle = handle;
        }

        public GPUTransferBuffer(GPUDevice device, in SDL3.SDL.GPUTransferBufferCreateInfo createInfo)
        {
            nint handle = SDL3.SDL.CreateGPUTransferBuffer(device.Handle, createInfo);
            if (handle == nint.Zero)
            {
                throw new InvalidOperationException($"転送バッファの作成に失敗しました: {SDL3.SDL.GetError()}");
            }

            Device = device;
            Handle = handle;
        }

        public void Dispose()
        {
            if (Handle == nint.Zero) return;

            SDL3.SDL.ReleaseGPUTransferBuffer(Device.Handle, Handle);
            Handle = nint.Zero;
        }
    }
}
