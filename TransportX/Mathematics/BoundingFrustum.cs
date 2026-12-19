using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Mathematics
{
    public readonly record struct BoundingFrustum
    {
        public Plane Near { get; }
        public Plane Far { get; }
        public Plane Left { get; }
        public Plane Right { get; }
        public Plane Top { get; }
        public Plane Bottom { get; }

        public BoundingFrustum(in Matrix4x4 viewProjection)
        {
            Near = Plane.Normalize(new Plane(
                -viewProjection.M13,
                -viewProjection.M23,
                -viewProjection.M33,
                -viewProjection.M43));

            Far = Plane.Normalize(new Plane(
                viewProjection.M13 - viewProjection.M14,
                viewProjection.M23 - viewProjection.M24,
                viewProjection.M33 - viewProjection.M34,
                viewProjection.M43 - viewProjection.M44));

            Left = Plane.Normalize(new Plane(
                -viewProjection.M14 - viewProjection.M11,
                -viewProjection.M24 - viewProjection.M21,
                -viewProjection.M34 - viewProjection.M31,
                -viewProjection.M44 - viewProjection.M41));

            Right = Plane.Normalize(new Plane(
                viewProjection.M11 - viewProjection.M14,
                viewProjection.M21 - viewProjection.M24,
                viewProjection.M31 - viewProjection.M34,
                viewProjection.M41 - viewProjection.M44));

            Top = Plane.Normalize(new Plane(
                viewProjection.M12 - viewProjection.M14,
                viewProjection.M22 - viewProjection.M24,
                viewProjection.M32 - viewProjection.M34,
                viewProjection.M42 - viewProjection.M44));

            Bottom = Plane.Normalize(new Plane(
                -viewProjection.M14 - viewProjection.M12,
                -viewProjection.M24 - viewProjection.M22,
                -viewProjection.M34 - viewProjection.M32,
                -viewProjection.M44 - viewProjection.M42));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ContainmentType Contains(in BoundingBox box)
        {
            ReadOnlySpan<Plane> planes = [Near, Far, Left, Right, Top, Bottom];

            bool intersects = false;
            for (int i = 0; i < 6; i++)
            {
                Plane plane = planes[i];

                Vector3 n = new(
                    0 <= plane.Normal.X ? box.Min.X : box.Max.X,
                    0 <= plane.Normal.Y ? box.Min.Y : box.Max.Y,
                    0 <= plane.Normal.Z ? box.Min.Z : box.Max.Z);

                if (0 < Plane.DotCoordinate(plane, n))
                {
                    return ContainmentType.Disjoint;
                }

                Vector3 p = new(
                    0 <= plane.Normal.X ? box.Max.X : box.Min.X,
                    0 <= plane.Normal.Y ? box.Max.Y : box.Min.Y,
                    0 <= plane.Normal.Z ? box.Max.Z : box.Min.Z);

                if (0 < Plane.DotCoordinate(plane, p))
                {
                    intersects = true;
                }
            }

            return intersects ? ContainmentType.Intersects : ContainmentType.Contains;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Intersects(in BoundingBox box)
        {
            ReadOnlySpan<Plane> planes = [Near, Far, Left, Right, Top, Bottom];

            for (int i = 0; i < 6; i++)
            {
                Plane plane = planes[i];

                Vector3 n = new(
                    0 <= plane.Normal.X ? box.Min.X : box.Max.X,
                    0 <= plane.Normal.Y ? box.Min.Y : box.Max.Y,
                    0 <= plane.Normal.Z ? box.Min.Z : box.Max.Z);

                if (0 < Plane.DotCoordinate(plane, n))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
