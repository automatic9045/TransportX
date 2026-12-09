using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;

namespace TransportX.Rendering
{
    [StructLayout(LayoutKind.Sequential)]
    public struct InstanceData
    {
        public static readonly int Size = Marshal.SizeOf<InstanceData>();

        public static readonly SDL.GPUVertexBufferDescription BufferDescription = new()
        {
            Slot = 1,
            Pitch = (uint)Size,
            InputRate = SDL.GPUVertexInputRate.Instance,
            InstanceStepRate = 0,
        };

        private static readonly SDL.GPUVertexAttribute[] AttributesKey = [
            new() { Location = 5, BufferSlot = 1, Format = SDL.GPUVertexElementFormat.Float4, Offset = 0 },
            new() { Location = 6, BufferSlot = 1, Format = SDL.GPUVertexElementFormat.Float4, Offset = 16 },
            new() { Location = 7, BufferSlot = 1, Format = SDL.GPUVertexElementFormat.Float4, Offset = 32 },
            new() { Location = 8, BufferSlot = 1, Format = SDL.GPUVertexElementFormat.Float4, Offset = 48 },
        ];
        public static ReadOnlySpan<SDL.GPUVertexAttribute> Attributes => AttributesKey;


        public Matrix4x4 World;

        public InstanceData()
        {
        }
    }
}
