using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class InstanceBuffer : IDisposable
    {
        public GPUBuffer Buffer { get; }
        public GPUTransferBuffer TransferBuffer { get; }
        public int Capacity { get; }
        public int Offset { get; set; }

        public InstanceBuffer(GPUDevice device, int capacity)
        {
            Capacity = capacity;

            uint byteSize = (uint)(InstanceData.Size * capacity);
            Buffer = new GPUBuffer(device, new SDL3.SDL.GPUBufferCreateInfo()
            {
                Usage = SDL3.SDL.GPUBufferUsageFlags.Vertex,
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

        public void Reset()
        {
            Offset = 0;
        }

        public void Dispose()
        {
            Buffer.Dispose();
            TransferBuffer.Dispose();
        }
    }
}
