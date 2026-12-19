using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Mathematics
{
    public readonly record struct BoundingSphere
    {
        public Vector3 Center { get; }
        public float Radius { get; }

        public BoundingSphere(Vector3 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in BoundingBox box)
        {
            Vector3 clamped = Vector3.Clamp(Center, box.Min, box.Max);
            return Vector3.DistanceSquared(Center, clamped) <= Radius * Radius;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ContainmentType Contains(in BoundingBox box)
        {
            if (!Intersects(box)) return ContainmentType.Disjoint;

            Vector3 maxDelta = Vector3.Max(Vector3.Abs(box.Min - Center), Vector3.Abs(box.Max - Center));
            return maxDelta.LengthSquared() <= Radius * Radius ? ContainmentType.Contains : ContainmentType.Intersects;
        }
    }
}
