using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public sealed class GPUSampler : IDisposable
    {
        private readonly GPUDevice Device;

        public nint Handle { get; private set; }
        public bool IsDisposed => Handle == nint.Zero;

        public GPUSampler(GPUDevice device, nint handle)
        {
            if (handle == nint.Zero) throw new ArgumentException("サンプラハンドルが無効です。", nameof(handle));

            Device = device;
            Handle = handle;
        }

        public GPUSampler(GPUDevice device, in SDL3.SDL.GPUSamplerCreateInfo createInfo)
        {
            nint handle = SDL3.SDL.CreateGPUSampler(device.Handle, createInfo);
            if (handle == nint.Zero)
            {
                throw new InvalidOperationException($"GPU サンプラーの作成に失敗しました: {SDL3.SDL.GetError()}");
            }

            Device = device;
            Handle = handle;
        }

        public void Dispose()
        {
            if (Handle == nint.Zero) return;

            SDL3.SDL.ReleaseGPUSampler(Device.Handle, Handle);
            Handle = nint.Zero;
        }
    }
}
