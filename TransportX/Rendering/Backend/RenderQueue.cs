using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D11;

using TransportX.Collections;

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
                World = Matrix4x4.Transpose(world),
            };
            perTarget.Add(instance);
        }

        public unsafe void Render(in DrawContext context)
        {
            int maxInstanceCount = (int)context.InstanceBuffer.Description.ByteWidth / InstanceData.Size;
            int bufferOffset = 0;
            Span<InstanceData> destination = default;

            try
            {
                foreach ((IInstancedDrawable target, PooledBuffer<InstanceData> perTarget) in Instances)
                {
                    ReadOnlySpan<InstanceData> remaining = perTarget.Span;
                    while (!remaining.IsEmpty)
                    {
                        if (bufferOffset == maxInstanceCount) FlushBatch(context, ref destination, ref bufferOffset);

                        if (destination.IsEmpty)
                        {
                            MappedSubresource mapped = context.DeviceContext.Map(context.InstanceBuffer, 0, MapMode.WriteDiscard, MapFlags.None);
                            destination = new Span<InstanceData>(mapped.DataPointer.ToPointer(), maxInstanceCount);
                        }

                        int count = int.Min(maxInstanceCount - bufferOffset, remaining.Length);
                        remaining[..count].CopyTo(destination.Slice(bufferOffset, count));
                        Batches.Add(new DrawBatch(target, bufferOffset, count));

                        bufferOffset += count;
                        remaining = remaining[count..];
                    }
                }

                FlushBatch(context, ref destination, ref bufferOffset);
            }
            finally
            {
                if (!destination.IsEmpty)
                {
                    context.DeviceContext.Unmap(context.InstanceBuffer, 0);
                }
                Batches.Clear();
            }


            void FlushBatch(in DrawContext drawContext, ref Span<InstanceData> mappedDestination, ref int offset)
            {
                if (Batches.Count == 0) return;

                drawContext.DeviceContext.Unmap(drawContext.InstanceBuffer, 0);
                mappedDestination = default;

                for (int i = 0; i < Batches.Count; i++)
                {
                    DrawBatch batch = Batches[i];
                    InstancedDrawContext instancedContext = new()
                    {
                        DrawContext = drawContext,
                        InstanceOffset = batch.InstanceOffset,
                        InstanceCount = batch.InstanceCount,
                    };
                    batch.Target.Draw(instancedContext);
                }

                Batches.Clear();
                offset = 0;
            }
        }


        private readonly record struct DrawBatch(IInstancedDrawable Target, int InstanceOffset, int InstanceCount);
    }
}
