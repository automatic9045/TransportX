using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;
using TransportX.Traffic;

namespace TransportX.Extensions.Traffic
{
    public class TrafficSensorDebugVisual : IDebugDrawable
    {
        private readonly IWorldObject Origin;

        private WireframeDebugModel? Model = null;

        public ITrafficEntity? Target { get; set; } = null;
        public bool IsTargetOncoming { get; set; } = false;

        public Vector4 DebugColor { get; set; } = Vector4.One;
        public string? DebugName
        {
            get => field;
            set => Model?.DebugName = field = value;
        }

        public TrafficSensorDebugVisual(IWorldObject origin)
        {
            Origin = origin;
        }

        public void Dispose()
        {
            Model?.Dispose();
        }

        public void Draw(in TransformedDrawContext context)
        {
            if (context.Layer != RenderLayer.Traffic) throw new InvalidOperationException();
            if (Target is null) return;

            if (Model is null)
            {
                Model = WireframeDebugModel.CreateLine(context.DeviceContext.Device, Material.Default(), Vector3.Zero, Vector3.UnitZ);
                DebugName = DebugName;
            }

            Vector3 origin = Origin.WorldPose.Pose.Position + context.ChunkOffset.Position;
            float lengthShift = IsTargetOncoming ? 0 : Target.Length;
            Vector3 worldDelta = Origin.GetOffset(Target) - Target.WorldPose.Pose.Direction * lengthShift;

            Model.Color = DebugColor;

            Matrix4x4 world = new(
                1, 0, 0, 0,
                0, 1, 0, 0,
                worldDelta.X, worldDelta.Y, worldDelta.Z, 0,
                origin.X, origin.Y, origin.Z, 1);
            context.DrawModel(Model, world);
        }
    }
}
