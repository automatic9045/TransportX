using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend
{
    public interface IGraphicsClient : IDisposable
    {
        IWindow Window { get; }
        SDL3.SDL.GPUTextureFormat SwapchainFormat { get; }
        SDL3.SDL.GPUTextureFormat DepthFormat { get; }
    }
}
