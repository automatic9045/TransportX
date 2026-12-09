using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend
{
    [StructLayout(LayoutKind.Sequential)]
    public struct LightData
    {
        public const uint TypePoint = 0;
        public const uint TypeSpot = 1;

        internal static readonly int Size = Marshal.SizeOf<LightData>();


        public Vector3 Position;
        public float Range;
        public Vector3 Color;
        public uint Type;
        public Vector3 Direction;
        public float InnerConeCos;
        public float OuterConeCos;
        public Vector3 Padding;
    }
}
