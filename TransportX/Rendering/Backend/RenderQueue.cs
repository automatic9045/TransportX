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
    public class RenderQueue : IRenderQueue
    {
        private readonly ConcurrentDictionary<IInstancedDrawable, PooledBuffer<InstanceData>> Instances = [];

        public RenderQueue()
        {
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
            foreach ((IInstancedDrawable target, PooledBuffer<InstanceData> perTarget) in Instances)
            {
                if (perTarget.Count == 0) continue;

                ReadOnlySpan<InstanceData> fullSpan = perTarget.Span;
                int maxInstanceCount = (int)context.InstanceBuffer.Description.ByteWidth / InstanceData.Size;

                for (int offset = 0; offset < fullSpan.Length; offset += maxInstanceCount)
                {
                    int count = int.Min(maxInstanceCount, fullSpan.Length - offset);
                    ReadOnlySpan<InstanceData> slice = fullSpan.Slice(offset, count);

                    MappedSubresource mapped = context.DeviceContext.Map(context.InstanceBuffer, 0, MapMode.WriteDiscard, MapFlags.None);
                    Span<InstanceData> destination = new(mapped.DataPointer.ToPointer(), count);
                    slice.CopyTo(destination);
                    context.DeviceContext.Unmap(context.InstanceBuffer, 0);

                    DrawContext instancedContext = context with
                    {
                        InstanceCount = count,
                    };
                    target.Draw(instancedContext);
                }
            }
        }
    }
}
