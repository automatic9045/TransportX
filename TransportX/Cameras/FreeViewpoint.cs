using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Spatial;

namespace TransportX.Cameras
{
    public class FreeViewpoint : Viewpoint
    {
        private new readonly Rotator Rotator;

        public Vector2 Angle => Rotator.Angle;

        public FreeViewpoint() : base()
        {
            Rotator = new Rotator();
        }

        public void Locate(CameraPose cameraPose)
        {
            Rotator.Update(cameraPose.Angle);
            WorldPose worldPose = new(cameraPose.Chunk, new Pose(cameraPose.Position, Rotator.Rotation));
            Locate(worldPose);
        }

        public override void Tick(TimeSpan elapsed, in ViewpointContext context)
        {
            if (context.Rotate != Vector2.Zero)
            {
                Rotator.Rotate(1.5f * FieldOfView * context.Rotate);
                WorldPose worldPose = WorldPose.ChangePose(new Pose(WorldPose.Pose.Position, Rotator.Rotation));
                Locate(worldPose);
            }

            if (context.Pan.HasValue && context.Pan.Value != Vector2.Zero)
            {
                Vector2 amount = 72 * new Vector2(-context.Pan.Value.X, context.Pan.Value.Y);

                Vector3 right = Vector3.Transform(Vector3.UnitX, WorldPose.Pose.Orientation);
                Vector3 forward = Vector3.Transform(Vector3.UnitZ, WorldPose.Pose.Orientation);
                right.Y = forward.Y = 0;

                right = Vector3.Normalize(right);
                forward = Vector3.Normalize(forward);

                Vector3 r = right * amount.X + forward * amount.Y;
                WorldPose worldPose = WorldPose * new Pose(r);
                Locate(worldPose);
            }

            if (context.Zoom != 0)
            {
                Move(new Pose(0, 0, 2 * context.Zoom));
            }
        }

        public override void Reset()
        {
            Rotator.Reset();

            Vector3 position = WorldPose.Pose.Position with
            {
                Y = 10,
            };
            WorldPose worldPose = WorldPose.ChangePose(new Pose(position, Rotator.Rotation));
            Locate(worldPose);
        }
    }
}
