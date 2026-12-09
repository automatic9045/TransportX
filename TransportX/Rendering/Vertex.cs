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
    public struct Vertex
    {
        public static readonly int Size = Marshal.SizeOf<Vertex>();

        public static readonly SDL.GPUVertexBufferDescription BufferDescription = new()
        {
            Slot = 0,
            Pitch = (uint)Size,
            InputRate = SDL.GPUVertexInputRate.Vertex,
            InstanceStepRate = 0,
        };

        private static readonly SDL.GPUVertexAttribute[] AttributesKey = [
            new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
            new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 12 },
            new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 28 },
            new() { Location = 3, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 40 },
            new() { Location = 4, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 56 },
        ];
        public static ReadOnlySpan<SDL.GPUVertexAttribute> Attributes => AttributesKey;


        public Vector3 Position;
        public Vector4 Color;
        public Vector3 Normal;
        public Vector4 Tangent;
        public Vector2 UV;

        public Vertex(Vector3 position, Vector3 normal, Vector4 tangent, Vector4 color, Vector2 uv)
        {
            Position = position;
            Normal = normal;
            Tangent = tangent;
            Color = color;
            UV = uv;
        }

        public Vertex(Vector3 position, Vector3 normal, Vector3 tangent, Vector4 color, Vector2 uv)
            : this(position, normal, new Vector4(tangent, 1), color, uv)
        {
        }

        public Vertex(Vector3 position, Vector4 color) : this(position, Vector3.UnitY, new Vector4(Vector3.UnitX, 1), color, Vector2.Zero)
        {
        }
    }
}
