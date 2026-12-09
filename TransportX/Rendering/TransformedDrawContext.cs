using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;

namespace TransportX.Rendering
{
    public readonly struct TransformedDrawContext
    {
        public required GPUDevice Device { get; init; }
        public required IRenderQueue RenderQueue { get; init; }
        public required ChunkIndex ChunkOffset { get; init; }
        public required ViewContext ViewContext { get; init; }
        public required RenderLayer Layer { get; init; }
        public required RenderPassPurpose Purpose { get; init; }

        public TransformedDrawContext()
        {
        }

        public void DrawModel(IModel model, in Matrix4x4 world)
        {
            model.Submit(RenderQueue, world);
        }
    }
}
