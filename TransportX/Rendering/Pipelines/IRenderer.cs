using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using TransportX.Cameras;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public interface IRenderer : IDisposable
    {
        private static readonly SDL.GPUVertexBufferDescription[] DefaultVertexBufferDescriptionsKey = [
            Vertex.BufferDescription,
            InstanceData.BufferDescription,
        ];
        public static ReadOnlySpan<SDL.GPUVertexBufferDescription> DefaultVertexBufferDescriptions => DefaultVertexBufferDescriptionsKey;

        private static readonly SDL.GPUVertexAttribute[] DefaultVertexAttributesKey = [
            .. Vertex.Attributes,
            .. InstanceData.Attributes,
        ];
        public static ReadOnlySpan<SDL.GPUVertexAttribute> DefaultVertexAttributes => DefaultVertexAttributesKey;


        float? CenterDepth { get; }

        void InitializeComponents(IEnumerable<ISceneCaptureComponent> components);
        void Render(ICamera camera, WorldBase world, TimeSpan elapsed);
    }
}
