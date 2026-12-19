using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Mathematics
{
    public readonly record struct BoundingBox
    {
        public static readonly BoundingBox Zero = new(Vector3.Zero, Vector3.Zero);


        public Vector3 Min { get; }
        public Vector3 Max { get; }

        public Vector3 Center => (Min + Max) * 0.5f;
        public float Width => Max.X - Min.X;
        public float Height => Max.Y - Min.Y;
        public float Depth => Max.Z - Min.Z;

        public BoundingBox(Vector3 min, Vector3 max)
        {
            Min = min;
            Max = max;
        }

        public static BoundingBox FromPoints(ReadOnlySpan<Vector3> points)
        {
            if (points.IsEmpty) return Zero;

            Vector3 min = points[0];
            Vector3 max = points[0];
            for (int i = 1; i < points.Length; i++)
            {
                min = Vector3.Min(min, points[i]);
                max = Vector3.Max(max, points[i]);
            }
            return new BoundingBox(min, max);
        }

        public static BoundingBox Merge(in BoundingBox original, in BoundingBox additional)
        {
            return new BoundingBox(Vector3.Min(original.Min, additional.Min), Vector3.Max(original.Max, additional.Max));
        }

        public static BoundingBox Transform(in BoundingBox box, in Matrix4x4 matrix)
        {
            Vector3 center = (box.Min + box.Max) * 0.5f;
            Vector3 extents = (box.Max - box.Min) * 0.5f;

            Vector3 transformedCenter = Vector3.Transform(center, matrix);
            Vector3 transformedExtents = new(
                float.Abs(matrix.M11) * extents.X + float.Abs(matrix.M21) * extents.Y + float.Abs(matrix.M31) * extents.Z,
                float.Abs(matrix.M12) * extents.X + float.Abs(matrix.M22) * extents.Y + float.Abs(matrix.M32) * extents.Z,
                float.Abs(matrix.M13) * extents.X + float.Abs(matrix.M23) * extents.Y + float.Abs(matrix.M33) * extents.Z);

            return new BoundingBox(transformedCenter - transformedExtents, transformedCenter + transformedExtents);
        }
    }
}
