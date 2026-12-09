using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Collections;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class RenderQueue : IRenderQueue, IDisposable
    {
        private readonly ConcurrentDictionary<IInstancedDrawable, PooledBuffer<InstanceData>> Instances = [];
        private readonly List<DrawBatch> Batches = [];

        public RenderQueue()
        {
        }

        public void Dispose()
        {
            foreach (PooledBuffer<InstanceData> perTarget in Instances.Values)
            {
                perTarget.Dispose();
            }
            Instances.Clear();
            Batches.Clear();
        }

        public void Clear()
        {
            foreach (PooledBuffer<InstanceData> perTarget in Instances.Values)
            {
                perTarget.Clear();
            }
            Batches.Clear();
        }

        public void Submit(IInstancedDrawable target, in Matrix4x4 world)
        {
            if (!Instances.TryGetValue(target, out PooledBuffer<InstanceData>? perTarget))
            {
                PooledBuffer<InstanceData> newBuffer = [];
                if (Instances.TryAdd(target, newBuffer))
                {
                    perTarget = newBuffer;
                }
                else
                {
                    newBuffer.Dispose();
                    perTarget = Instances[target];
                }
            }

            InstanceData instance = new()
            {
                World = world,
            };
            perTarget.Add(instance);
        }

        public unsafe void Upload(GPUDevice device, GPUCommandBuffer commandBuffer, InstanceBuffer instanceBuffer)
        {
            Batches.Clear();

            int totalCount = 0;
            foreach (PooledBuffer<InstanceData> perTarget in Instances.Values)
            {
                totalCount += perTarget.Span.Length;
            }
            if (totalCount == 0) return;

            int bufferOffset = instanceBuffer.Offset;
            bool cycle = bufferOffset == 0 || instanceBuffer.Capacity < bufferOffset + totalCount;
            if (cycle)
            {
                bufferOffset = 0;
            }

            int startOffset = bufferOffset;
            int writtenCount = 0;

            nint pDestination = SDL3.SDL.MapGPUTransferBuffer(device.Handle, instanceBuffer.TransferBuffer.Handle, cycle);
            try
            {
                Span<InstanceData> destination = new(pDestination.ToPointer(), instanceBuffer.Capacity);
                foreach ((IInstancedDrawable target, PooledBuffer<InstanceData> perTarget) in Instances)
                {
                    ReadOnlySpan<InstanceData> source = perTarget.Span;
                    if (source.IsEmpty) continue;

                    int remainingCapacity = instanceBuffer.Capacity - bufferOffset;
                    if (remainingCapacity <= 0) break;

                    int count = int.Min(remainingCapacity, source.Length);
                    source[..count].CopyTo(destination.Slice(bufferOffset, count));
                    Batches.Add(new DrawBatch(target, bufferOffset, count));

                    bufferOffset += count;
                    writtenCount += count;
                }
            }
            finally
            {
                SDL3.SDL.UnmapGPUTransferBuffer(device.Handle, instanceBuffer.TransferBuffer.Handle);
            }

            instanceBuffer.Offset = bufferOffset;
            if (writtenCount == 0) return;

            uint byteOffset = (uint)(startOffset * InstanceData.Size);
            uint byteSize = (uint)(writtenCount * InstanceData.Size);

            GPUCopyPass copyPass = new(SDL3.SDL.BeginGPUCopyPass(commandBuffer.Handle));
            SDL3.SDL.GPUTransferBufferLocation sourceLocation = new()
            {
                TransferBuffer = instanceBuffer.TransferBuffer.Handle,
                Offset = byteOffset,
            };
            SDL3.SDL.GPUBufferRegion destinationRegion = new()
            {
                Buffer = instanceBuffer.Buffer.Handle,
                Offset = byteOffset,
                Size = byteSize,
            };
            SDL3.SDL.UploadToGPUBuffer(copyPass.Handle, sourceLocation, destinationRegion, cycle);
            SDL3.SDL.EndGPUCopyPass(copyPass.Handle);
        }

        public void Render(in DrawContext context)
        {
            for (int i = 0; i < Batches.Count; i++)
            {
                DrawBatch batch = Batches[i];
                InstancedDrawContext instancedContext = new()
                {
                    DrawContext = context,
                    InstanceOffset = batch.InstanceOffset,
                    InstanceCount = batch.InstanceCount,
                };
                batch.Target.Draw(instancedContext);
            }
        }


        private readonly record struct DrawBatch(IInstancedDrawable Target, int InstanceOffset, int InstanceCount);
    }
}
