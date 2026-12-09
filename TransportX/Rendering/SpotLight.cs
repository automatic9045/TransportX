using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public class SpotLight : Light
    {
        public Pose Pose { get; set; } = Pose.Identity;
        public override Vector3 Position
        {
            get => Pose.Position;
            set => Pose = new Pose(value, Pose.Orientation);
        }

        public float InnerConeAngle
        {
            get;
            set => field = float.Clamp(value, 0, float.Pi);
        } = float.Pi / 6;
        public float OuterConeAngle
        {
            get;
            set => field = float.Clamp(value, 0, float.Pi);
        } = float.Pi / 4;
    }
}
