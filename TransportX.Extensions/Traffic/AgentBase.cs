using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Bodies;
using TransportX.Network;
using TransportX.Physics;
using TransportX.Rendering;
using TransportX.Spatial;
using TransportX.Traffic;

namespace TransportX.Extensions.Traffic
{
    public abstract class AgentBase : RigidBody, IAutonomousEntity
    {
        private WireframeDebugModel? DebugModel = null;

        public abstract IRouteNavigator Navigator { get; }
        public abstract ILaneTracker LaneTracker { get; }
        public abstract IPoseSolver PoseSolver { get; }
        public abstract ITrafficSensor Sensor { get; }
        public abstract IDriver Driver { get; }

        public float Width => LaneTracker.Width;
        public float Height => LaneTracker.Height;
        public float Length => LaneTracker.Length;

        public bool IsEnabled => LaneTracker.IsEnabled;
        public ILanePath? Path => LaneTracker.Path;
        public EntityDirection Heading => LaneTracker.Heading;
        public float S => LaneTracker.S;
        public float SVelocity => LaneTracker.SVelocity;

        protected ColorRgba DebugColor
        {
            get => field;
            set => DebugModel?.Color = field = value;
        } = ColorRgba.FromSrgb(0, 0, 1);

        protected AgentBase(IPhysicsHost physicsHost) : base(physicsHost)
        {
        }

        public override void Dispose()
        {
            Path?.Exit(this);
            LaneTracker.PathChanged -= OnPathChanged;

            base.Dispose();
            DebugModel?.Dispose();
            Sensor.Dispose();
        }

        public bool Spawn(ILanePath path, EntityDirection heading, float s)
        {
            FlowDirections direction = heading == EntityDirection.Forward ? FlowDirections.Out : FlowDirections.In;
            if (!path.Directions.HasFlag(direction)) throw new ArgumentException("進行方向が進路の方向と一致しません。", nameof(heading));

            LaneTracker.PathChanged -= OnPathChanged;
            LaneTracker.PathChanged += OnPathChanged;

            LaneTracker.Initialize(path, heading, s);

            Tick(TimeSpan.Zero);
            TeleportTo(WorldPose);
            return true;
        }

        private void OnPathChanged(ILanePath? oldPath, ILanePath? newPath)
        {
            oldPath?.Exit(this);
            newPath?.Enter(this);
        }

        public override void Tick(TimeSpan elapsed)
        {
            if (!IsEnabled) return;
            if (Path is null) throw new InvalidOperationException();

            Sensor.Tick(Navigator.PlannedRoute, elapsed);
            Driver.Tick(elapsed);

            LaneTracker.Tick(Driver.Acceleration, elapsed);
            if (!LaneTracker.IsEnabled) return;

            LanePathView pathView = new(Path!, Heading);
            PoseSolver.Tick(LaneTracker.History, pathView, pathView.ToViewS(S), elapsed);
            Locate(PoseSolver.WorldPose);
        }

        public override void Draw<TCuller>(in TransformedDrawContext context, in TCuller culler)
        {
            if (!IsEnabled) return;
            base.Draw(context, culler);

            if (context.Layer == RenderLayer.Traffic)
            {
                if (DebugModel is null)
                {
                    DebugModel = this.CreateDebugModel(context.Device);
                    DebugModel.DebugName = GetType().Name;
                    DebugModel.Color = DebugColor;
                }

                Matrix4x4 world = (WorldPose.Pose * context.ChunkOffset.Pose).ToMatrix4x4();
                context.DrawModel(DebugModel, world);
            }
        }
    }
}
