using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Vortice.Mathematics;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class RenderTarget : IDisposable
    {
        public SizeI Size { get; }
        public SDL3.SDL.GPUTextureFormat Format { get; }
        public GPUTexture Texture { get; }

        public RenderTarget(GPUDevice device, in SDL3.SDL.GPUTextureCreateInfo createInfo)
        {
            Size = new SizeI((int)createInfo.Width, (int)createInfo.Height);
            Format = createInfo.Format;

            Texture = new GPUTexture(device, createInfo);
        }

        public void Dispose()
        {
            Texture.Dispose();
        }
    }
}
