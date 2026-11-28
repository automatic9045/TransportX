using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D11;

using TransportX.Rendering.Backend;
using TransportX.Spatial;

namespace TransportX.Rendering
{
    public readonly struct TransformedDrawContext
    {
        public required ID3D11DeviceContext DeviceContext { get; init; }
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
