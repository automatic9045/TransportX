using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Spatial;

using TransportX.Extensions.Mathematics;

namespace TransportX.Extensions.Network.Paths
{
    public class StraightLanePath : LanePath
    {
        protected readonly LinearPoseCurve Curve;

        public override float Length => Curve.Length;

        public StraightLanePath(string name, LanePin from, LanePin to, LaneTrafficGroup allowedTraffic) : base(name, from, to, allowedTraffic)
        {
            Curve = new LinearPoseCurve(Pose.CreateRotationY(float.Pi) * from.LocalPose, to.LocalPose);
        }

        public StraightLanePath(string name, LanePin from, LanePin to) : this(name, from, to, from.Definition.AllowedTraffic)
        {
        }

        protected override Pose GetLocalPoseCore(float s) => Curve.GetPose(s);

        public override LaneWidth GetWidth(float s)
        {
            return LaneWidth.Lerp(FromWidth, To.Definition.Width, s / Length);
        }

        public override float ProjectToS(in WorldPose pose)
        {
            if (Length < 1e-3f) return 0;

            WorldPose startPose = GetWorldPose(0);
            WorldPose endPose = GetWorldPose(Length);

            Vector3 line = startPose.GetOffset(endPose);
            float lineLengthSquared = line.LengthSquared();
            if (lineLengthSquared < 1e-6f) return 0;

            Vector3 targetOffset = startPose.GetOffset(pose);
            float projectionRatio = Vector3.Dot(targetOffset, line) / lineLengthSquared;

            return float.Clamp(projectionRatio * Length, 0, Length);
        }
    }
}
