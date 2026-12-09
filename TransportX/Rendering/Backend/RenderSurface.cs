using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Vortice.Mathematics;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public readonly struct RenderSurface
    {
        public GPUTexture? ColorTexture { get; init; }
        public GPUTexture? DepthTexture { get; init; }
        public required SizeI Size { get; init; }
        public required SDL3.SDL.GPUTextureFormat ColorFormat { get; init; }
        public SDL3.SDL.GPUTextureFormat DepthFormat { get; init; }
    }
}
