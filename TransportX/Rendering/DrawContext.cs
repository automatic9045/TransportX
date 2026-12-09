using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public readonly struct DrawContext
    {
        public required GPUCommandBuffer CommandBuffer { get; init; }
        public required GPURenderPass RenderPass { get; init; }
        public required GPUBuffer InstanceBuffer { get; init; }
        public GPUSampler? MaterialSampler { get; init; }
        public GPUTexture? DummyTexture { get; init; }
        public bool BindMaterial { get; init; } = true;

        public DrawContext()
        {
        }
    }
}
