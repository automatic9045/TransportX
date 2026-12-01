using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;

using TransportX.Extensions.Mathematics;

namespace TransportX.Extensions.Network.Paths
{
    public class BezierLanePath : LanePath
    {
        protected readonly BezierPoseCurve Curve;

        public override float Length => Curve.Length;

        public BezierLanePath(string name, LanePin from, LanePin to, LaneTrafficGroup allowedTraffic) : base(name, from, to, allowedTraffic)
        {
            Curve = new BezierPoseCurve(Pose.CreateRotationY(float.Pi) * from.LocalPose, to.LocalPose);
        }

        public BezierLanePath(string name, LanePin from, LanePin to) : this(name, from, to, from.Definition.AllowedTraffic)
        {
        }

        protected override Pose GetLocalPoseCore(float s) => Curve.GetPose(s);

        public override LaneWidth GetWidth(float s)
        {
            return LaneWidth.Lerp(FromWidth, To.Definition.Width, s / Length);
        }
    }
}
