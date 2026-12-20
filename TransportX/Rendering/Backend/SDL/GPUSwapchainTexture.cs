using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    public readonly record struct GPUSwapchainTexture(nint Handle)
    {
        public bool IsNull => Handle == nint.Zero;
    }
}
