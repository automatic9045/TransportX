using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D11;
using Vortice.DXGI;

namespace TransportX.Rendering
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex
    {
        private static readonly InputElementDescription[] InputElementsKey = [
            new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("COLOR", 0, Format.R32G32B32A32_Float, InputElementDescription.AppendAligned, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("NORMAL", 0, Format.R32G32B32_Float, InputElementDescription.AppendAligned, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("TANGENT", 0, Format.R32G32B32A32_Float, InputElementDescription.AppendAligned, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, InputElementDescription.AppendAligned, 0, InputClassification.PerVertexData, 0),
        ];
        public static ReadOnlySpan<InputElementDescription> InputElements => InputElementsKey;

        public static readonly int Size = Marshal.SizeOf<Vertex>();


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
