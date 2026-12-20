using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;


using TransportX.Audio;
using TransportX.Bodies;
using TransportX.Cameras;
using TransportX.Components;
using TransportX.Dependency;
using TransportX.Diagnostics;
using TransportX.Input;
using TransportX.Input.Configuration;
using TransportX.Network;
using TransportX.Physics;
using TransportX.Rendering;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;
using TransportX.Traffic;
using TransportX.Worlds;

namespace TransportX.Avatars
{
    public abstract class AvatarBase : RigidBody, ITrafficEntity
    {
        private WireframeDebugModel DebugModel;

        public IAvatarInfo Info { get; }
        public Platform Platform { get; }
        public IGraphicsHost GraphicsHost { get; }
        public IGraphicsClient GraphicsClient { get; }
        public IAudioHost AudioHost { get; }
        public IAudioClient AudioClient { get; }
        public IInputHost InputHost { get; }
        public IInputClient InputClient { get; }
        public IPhysicsHost PhysicsHost { get; }
        public IRenderer Renderer { get; }
        public IErrorCollector ErrorCollector { get; }
        public PluginLoadContext AppContext { get; }
        public PluginLoadContext WorldContext { get; }
        public PluginLoadContext AvatarContext { get; }
        public ITimeManager TimeManager { get; }
        public ICamera Camera { get; }
        public WorldBase World { get; }

        public string Location { get; protected set; }
        public string BaseDirectory { get; protected set; }

        public InputProfile InputProfile { get; protected set; } = InputProfile.Empty(string.Empty);

        public Viewpoint DriverViewpoint { get; protected set; }
        public Viewpoint PassengerViewpoint { get; protected set; }
        public Viewpoint BirdViewpoint { get; protected set; }

        public float Width
        {
            get;
            protected set
            {
                field = value;
                UpdateDebugModel();
            }
        } = 2;
        public float Height
        {
            get;
            protected set
            {
                field = value;
                UpdateDebugModel();
            }
        } = 2;
        public float Length
        {
            get;
            protected set
            {
                field = value;
                UpdateDebugModel();
            }
        } = 2;

        public abstract bool IsEnabled { get; }
        public abstract ILanePath? Path { get; }
        public abstract EntityDirection Heading { get; }
        public abstract float S { get; }
        public abstract float SVelocity { get; }

        public IComponentCollection<IComponent> Components { get; } = new ComponentCollection<IComponent>();
        public ComponentEngine ComponentEngine { get; } = new();

        protected ColorRgba DebugColor
        {
            get;
            set => field = DebugModel.Color = value;
        } = ColorRgba.FromSrgb(1, 0, 0);

        public AvatarBase(PluginLoadContext context, AvatarBuilder builder) : base(builder.World.PhysicsHost)
        {
            Info = builder.Info;
            Platform = builder.World.Platform;
            GraphicsHost = builder.World.GraphicsHost;
            GraphicsClient = builder.World.GraphicsClient;
            AudioHost = builder.World.AudioHost;
            AudioClient = builder.World.AudioClient;
            InputHost = builder.World.InputHost;
            InputClient = builder.World.InputClient;
            PhysicsHost = builder.World.PhysicsHost;
            Renderer = builder.World.Renderer;
            ErrorCollector = builder.World.ErrorCollector;
            AppContext = builder.World.AppContext;
            WorldContext = builder.World.WorldContext;
            AvatarContext = context;
            TimeManager = builder.World.TimeManager;
            Camera = builder.World.Camera;
            World = builder.World;

            Location = builder.Info.Path;
            BaseDirectory = System.IO.Path.GetDirectoryName(Location)!;

            DriverViewpoint = new DriverViewpoint(this, [new ViewpointPreset(new SixDoF(0, 1.5f, 0))]);
            PassengerViewpoint = new PassengerViewpoint(this, [new ViewpointPreset(new SixDoF(0, 1.5f, 0))]);
            BirdViewpoint = new BirdViewpoint(this, Pose.Identity, 20, new Vector2(0.3f, 0));

            UpdateDebugModel();
        }

        public override void Dispose()
        {
            ComponentEngine.Dispose();
            base.Dispose();
            DebugModel.Dispose();
        }

        [MemberNotNull(nameof(DebugModel))]
        private void UpdateDebugModel()
        {
            DebugModel?.Dispose();

            DebugModel = this.CreateDebugModel(GraphicsHost.Device);
            DebugModel.DebugName = GetType().Name;
            DebugModel.Color = DebugColor;
        }

        public virtual void OnStart()
        {
            ComponentEngine.Register(Components);
            ComponentEngine.OnStart();
        }

        public new ChunkIndex TeleportTo(WorldPose worldPose)
        {
            return base.TeleportTo(worldPose);
        }

        public abstract bool Spawn(ILanePath path, EntityDirection heading, float s);

        public override void SubTick(TimeSpan elapsed)
        {
            ComponentEngine.SubTick(elapsed);
            base.SubTick(elapsed);
        }

        public override void Tick(TimeSpan elapsed)
        {
            ComponentEngine.Tick(elapsed, TimeManager.Now);
            base.Tick(elapsed);
        }

        public override void Draw<TCuller>(in TransformedDrawContext context, in TCuller culler)
        {
            base.Draw(context, culler);

            if (context.Layer == RenderLayer.Traffic)
            {
                Matrix4x4 world = (WorldPose.Pose * context.ChunkOffset.Pose).ToMatrix4x4();
                context.DrawModel(DebugModel, world);
            }
        }
    }
}
