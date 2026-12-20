using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public readonly struct RenderSurface
    {
        public required Size Size { get; init; }

        public GPUTexture? ColorTexture { get; init; }
        public SDL3.SDL.GPUTextureFormat ColorFormat { get; init; }
        public uint ColorLayerOrDepthPlane { get; init; }

        public GPUTexture? DepthTexture { get; init; }
        public SDL3.SDL.GPUTextureFormat DepthFormat { get; init; }

        public RenderSurface()
        {
        }
    }
}
