using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public readonly struct DrawContext
    {
        public required GPUCommandBuffer CommandBuffer { get; init; }
        public required GPURenderPass RenderPass { get; init; }
        public required GPUBuffer InstanceBuffer { get; init; }
        public GPUSampler? MaterialSampler { get; init; } = null;
        public GPUTexture? DummyTexture { get; init; } = null;
        public bool BindMaterial { get; init; } = true;

        /// <summary>
        /// バグ <see href="https://github.com/libsdl-org/SDL/issues/16369"/> を回避するための暫定的な機能です。
        /// </summary>
        internal D3D12LightBufferWorkaround? LightBufferWorkaround { get; init; } = null;

        public DrawContext()
        {
        }
    }
}
