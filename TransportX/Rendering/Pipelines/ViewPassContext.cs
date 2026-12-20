using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend;
using TransportX.Spatial;

namespace TransportX.Rendering.Pipelines
{
    public readonly struct ViewPassContext
    {
        public required RenderSurface Surface { get; init; }
        public required RenderPassOutputMode OutputMode { get; init; }
        public required SDL.GPULoadOp ColorLoadOperation { get; init; }

        public required ViewContext ViewContext { get; init; }

        public required RenderPassPurpose Purpose { get; init; }
        public required RenderPassFlags Flags { get; init; }
        public required RendererOptions Options { get; init; }

        public ViewPassContext()
        {
        }
    }
}
