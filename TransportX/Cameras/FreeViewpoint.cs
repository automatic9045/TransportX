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
        private const float MinFocusDistance = 5;
        private const float MaxFocusDistance = 500;


        private new readonly Rotator Rotator;

        private float? PanFocusDistance = null;

        public Vector2 Angle => Rotator.Angle;

        public FreeViewpoint() : base()
        {
            Rotator = new Rotator();
        }

        public void Locate(CameraPose cameraPose)
        {
            PanFocusDistance = null;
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

            if (context.Pan.HasValue)
            {
                PanFocusDistance ??= GetFocusDistance(context);
                if (context.Pan.Value != Vector2.Zero)
                {
                    float worldPerScreenHeight = 2 * PanFocusDistance.Value * float.Tan(FieldOfView * 0.5f);
                    Vector2 amount = worldPerScreenHeight * new Vector2(-context.Pan.Value.X, context.Pan.Value.Y);

                    Quaternion yawRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rotator.Angle.Y);
                    Vector3 right = Vector3.Transform(Vector3.UnitX, yawRotation);
                    Vector3 forward = Vector3.Transform(Vector3.UnitZ, yawRotation);

                    Vector3 r = right * amount.X + forward * amount.Y;
                    WorldPose worldPose = WorldPose * new Pose(r);
                    Locate(worldPose);
                }
            }
            else
            {
                PanFocusDistance = null;
            }

            if (context.Zoom != 0)
            {
                float distance = GetFocusDistance(context);
                float speed = float.Clamp(distance * 0.1f, 1, 50);
                Move(new Pose(0, 0, speed * context.Zoom));
            }
        }

        private float GetFocusDistance(in ViewpointContext context)
        {
            float distance = context.FocusDistance ?? float.Abs(WorldPose.Pose.Position.Y);
            return float.Clamp(distance, MinFocusDistance, MaxFocusDistance);
        }

        public override void Reset()
        {
            PanFocusDistance = null;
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
