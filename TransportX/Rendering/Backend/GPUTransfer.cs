using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    internal static class GPUTransfer
    {
        public static unsafe GPUBuffer CreateAndUploadBuffer<T>(GPUDevice device, SDL3.SDL.GPUBufferUsageFlags usage, ReadOnlySpan<T> data)
            where T : unmanaged
        {
            uint byteSize = (uint)(data.Length * sizeof(T));
            GPUBuffer buffer = new(device, new SDL3.SDL.GPUBufferCreateInfo()
            {
                Usage = usage,
                Size = byteSize,
            });
            if (byteSize == 0) return buffer;

            try
            {
                using GPUTransferBuffer transferBuffer = new(device, new SDL3.SDL.GPUTransferBufferCreateInfo()
                {
                    Usage = SDL3.SDL.GPUTransferBufferUsage.Upload,
                    Size = byteSize,
                });

                nint mapped = SDL3.SDL.MapGPUTransferBuffer(device.Handle, transferBuffer.Handle, false);
                try
                {
                    MemoryMarshal.AsBytes(data).CopyTo(new Span<byte>(mapped.ToPointer(), (int)byteSize));
                }
                finally
                {
                    SDL3.SDL.UnmapGPUTransferBuffer(device.Handle, transferBuffer.Handle);
                }

                GPUCommandBuffer cmd = new(SDL3.SDL.AcquireGPUCommandBuffer(device.Handle));
                GPUCopyPass copyPass = new(SDL3.SDL.BeginGPUCopyPass(cmd.Handle));
                SDL3.SDL.UploadToGPUBuffer(
                    copyPass.Handle,
                    new SDL3.SDL.GPUTransferBufferLocation() { TransferBuffer = transferBuffer.Handle, Offset = 0 },
                    new SDL3.SDL.GPUBufferRegion() { Buffer = buffer.Handle, Offset = 0, Size = byteSize },
                    false);
                SDL3.SDL.EndGPUCopyPass(copyPass.Handle);
                SDL3.SDL.SubmitGPUCommandBuffer(cmd.Handle);

                return buffer;
            }
            catch
            {
                buffer.Dispose();
                throw;
            }
        }
    }
}
