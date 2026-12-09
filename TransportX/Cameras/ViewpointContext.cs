using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Cameras
{
    public readonly struct ViewpointContext
    {
        public required Vector2? Pan { get; init; }
        public required Vector2 Rotate { get; init; }
        public required float Zoom { get; init; }
        public required float? FocusDistance { get; init; }
    }
}
