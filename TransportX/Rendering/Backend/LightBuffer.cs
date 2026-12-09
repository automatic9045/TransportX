using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class LightBuffer : IDisposable
    {
        public GPUBuffer Buffer { get; }
        public GPUTransferBuffer TransferBuffer { get; }
        public int Capacity { get; }

        public LightBuffer(GPUDevice device, int capacity)
        {
            Capacity = capacity;

            uint byteSize = (uint)(LightData.Size * capacity);
            Buffer = new GPUBuffer(device, new SDL3.SDL.GPUBufferCreateInfo()
            {
                Usage = SDL3.SDL.GPUBufferUsageFlags.GraphicsStorageRead,
                Size = byteSize,
            });
            try
            {
                TransferBuffer = new GPUTransferBuffer(device, new SDL3.SDL.GPUTransferBufferCreateInfo()
                {
                    Usage = SDL3.SDL.GPUTransferBufferUsage.Upload,
                    Size = byteSize,
                });
            }
            catch
            {
                Buffer.Dispose();
                throw;
            }
        }

        public unsafe void Upload(GPUDevice device, GPUCommandBuffer commandBuffer, ReadOnlySpan<LightData> lights)
        {
            if (lights.IsEmpty) return;

            int count = int.Min(lights.Length, Capacity);
            uint byteSize = (uint)(count * LightData.Size);

            nint pDestination = SDL3.SDL.MapGPUTransferBuffer(device.Handle, TransferBuffer.Handle, true);
            try
            {
                MemoryMarshal.AsBytes(lights[..count]).CopyTo(new Span<byte>(pDestination.ToPointer(), (int)byteSize));
            }
            finally
            {
                SDL3.SDL.UnmapGPUTransferBuffer(device.Handle, TransferBuffer.Handle);
            }

            GPUCopyPass copyPass = new(SDL3.SDL.BeginGPUCopyPass(commandBuffer.Handle));
            SDL3.SDL.GPUTransferBufferLocation source = new()
            {
                TransferBuffer = TransferBuffer.Handle,
                Offset = 0,
            };
            SDL3.SDL.UploadToGPUBuffer(
                copyPass.Handle,
                source,
                new SDL3.SDL.GPUBufferRegion()
                {
                    Buffer = Buffer.Handle,
                    Offset = 0,
                    Size = byteSize,
                },
                true);
            OnUpload(copyPass, source, byteSize);
            SDL3.SDL.EndGPUCopyPass(copyPass.Handle);
        }

        public virtual void Bind(GPURenderPass renderPass, uint slot)
        {
            SDL3.SDL.BindGPUFragmentStorageBuffers(renderPass.Handle, slot, [Buffer.Handle], 1);
        }

        /// <summary>
        /// バグ <see href="https://github.com/libsdl-org/SDL/issues/16369"/> を回避するための暫定的な機能です。
        /// </summary>
        internal virtual void BindPerDraw(GPURenderPass renderPass, uint slot)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        /// バグ <see href="https://github.com/libsdl-org/SDL/issues/16369"/> を回避するための暫定的な機能です。
        /// </summary>
        private protected virtual void OnUpload(GPUCopyPass copyPass, in SDL3.SDL.GPUTransferBufferLocation source, uint byteSize)
        {
            throw new NotSupportedException();
        }

        public virtual void Dispose()
        {
            TransferBuffer.Dispose();
            Buffer.Dispose();
        }
    }
}
