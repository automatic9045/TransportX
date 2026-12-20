using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    public readonly struct RenderResourceSet : IDisposable
    {
        public required RenderContext Context { get; init; }
        public required ViewPipeline ViewPipeline { get; init; }

        public required InstanceBuffer InstanceBuffer { get; init; }
        public required LightBuffer LightBuffer { get; init; }

        public required GPUTexture DummyTexture { get; init; }
        public required GPUTexture DummyCubeTexture { get; init; }
        public required GPUSampler LinearClampSampler { get; init; }

        public RenderResourceSet()
        {
        }

        public void Dispose()
        {
            InstanceBuffer.Dispose();
            LightBuffer.Dispose();
            DummyTexture.Dispose();
            DummyCubeTexture.Dispose();
            LinearClampSampler.Dispose();
        }
    }
}
