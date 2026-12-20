using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using BepuPhysics;

using TransportX.Audio;
using TransportX.Avatars;
using TransportX.Bodies;
using TransportX.Cameras;
using TransportX.Collections;
using TransportX.Components;
using TransportX.Dependency;
using TransportX.Diagnostics;
using TransportX.Environment;
using TransportX.Input;
using TransportX.Input.Configuration;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Pipelines;
using TransportX.Physics;
using TransportX.Spatial;
using TransportX.Traffic;

namespace TransportX.Worlds
{
    public abstract class WorldBase : IDisposable
    {
        private ChunkIndex OldCameraChunk = new(int.MinValue, int.MinValue);

        public IWorldInfo Info { get; }
        public Platform Platform { get; }
        public IGraphicsHost GraphicsHost { get; }
        public IGraphicsClient GraphicsClient { get; }
        public IAudioHost AudioHost { get; }
        public IAudioClient AudioClient { get; }
        public IInputHost InputHost { get; }
        public IInputClient InputClient { get; }
        public IPhysicsHost PhysicsHost { get; }
        public IRenderer Renderer { get; }
        public WorldOptions Options { get; }
        public IErrorCollector ErrorCollector { get; }
        public PluginLoadContext AppContext { get; }
        public PluginLoadContext WorldContext { get; }
        public TimeManager TimeManager { get; }
        public ICamera Camera { get; }

        public string Location { get; protected set; }
        public string BaseDirectory { get; protected set; }

        public abstract IModelCollection Models { get; }
        public abstract ISoundCollection Sounds { get; }

        public List<TransformedModel> BackgroundModels { get; } = [];
        public ChunkCollection Chunks { get; } = [];
        public BodyCollection Bodies { get; } = [];

        protected readonly TrafficRegistry TrafficKey = new();
        public ITrafficRegistry Traffic => TrafficKey;

        public InputProfile InputProfile { get; protected set; } = InputProfile.Empty(string.Empty);

        public EnvironmentProfile DefaultEnvironment { get; protected set; } = EnvironmentProfile.Default;
        public DirectionalLight DirectionalLight { get; protected set; } = DirectionalLight.Default;
        public WorldPose DefaultCameraPose { get; protected set; } = WorldPose.Zero;

        /// <summary>
        /// ワールド全体にアタッチされているコンポーネントの一覧を取得します。
        /// </summary>
        public IComponentCollection<IComponent> Components { get; } = new ComponentCollection<IComponent>();

        /// <summary>
        /// ワールドに関連する全てのコンポーネントを管理するエンジンを取得します。
        /// </summary>
        public ComponentEngine ComponentEngine { get; } = new();

        public AvatarBase? Avatar { get; set; } = null;

        public WorldBase(PluginLoadContext context, WorldBuilder builder)
        {
            Info = builder.Info;
            Platform = builder.Platform;
            GraphicsHost = builder.GraphicsHost;
            GraphicsClient = builder.GraphicsClient;
            AudioHost = builder.AudioHost;
            AudioClient = builder.AudioClient;
            InputHost = builder.InputHost;
            PhysicsHost = builder.PhysicsHost;
            Renderer = builder.Renderer;
            Options = builder.Options;
            ErrorCollector = builder.ErrorCollector;
            AppContext = builder.AppContext;
            WorldContext = context;
            TimeManager = builder.TimeManager;
            InputClient = builder.InputClient;
            Camera = builder.Camera;

            Location = builder.Info.Path;
            BaseDirectory = Path.GetDirectoryName(Location)!;

            Bodies.Added += body => { if (body is ITrafficEntity entity) TrafficKey.Register(entity); };
            Bodies.Removed += body => { if (body is ITrafficEntity entity) TrafficKey.Unregister(entity); };
        }

        public virtual void Dispose()
        {
            ComponentEngine.Dispose();

            Chunks.Dispose();
            Bodies.Dispose();

            Models.Dispose();
        }

        public virtual void OnStart()
        {
#if DEBUG
            Validate();
#else
            if (Options.IsDebugMode) Validate();
#endif

            ComponentEngine.Register(Components);
            Chunks.RegisterComponents(ComponentEngine);

            ComponentEngine.OnStart();
        }

        protected virtual void Validate()
        {
            List<StaticHandle> validStaticHandles = Enumerable.Range(0, PhysicsHost.Simulation.Statics.HandleToIndex.Length)
                .Select(i => new StaticHandle(i))
                .Where(PhysicsHost.Simulation.Statics.StaticExists)
                .ToList();

            List<BodyHandle> validBodyHandles = Enumerable.Range(0, PhysicsHost.Simulation.Bodies.HandleToLocation.Length)
                .Select(i => new BodyHandle(i))
                .Where(PhysicsHost.Simulation.Bodies.BodyExists)
                .ToList();

            foreach (Chunk chunk in Chunks)
            {
                RemoveAttachedHandles(chunk.Models);
                RemoveAttachedHandles(chunk.Network.SelectMany(e => e.Models));
            }
            foreach (RigidBody body in Bodies)
            {
                RemoveAttachedHandles(body.Structure);
            }

            if (validStaticHandles.Count != 0)
            {
                throw new Exception($"正常に管理されていない物理モデル (静的) を {validStaticHandles.Count} 個検出しました。これは不正な衝突判定を生じさせる原因となります。");
            }

            if (validBodyHandles.Count != 0)
            {
                throw new Exception($"正常に管理されていない物理モデル (剛体) を {validBodyHandles.Count} 個検出しました。これは不正な衝突判定を生じさせる原因となります。");
            }


            void RemoveAttachedHandles(IEnumerable<TransformedModel> models)
            {
                foreach (TransformedModel model in models)
                {
                    switch (model)
                    {
                        case BodyTransformedModel bodyModel:
                            validBodyHandles.Remove(bodyModel.Handle);
                            break;

                        case StaticTransformedModel staticModel:
                            validStaticHandles.Remove(staticModel.Handle);
                            break;
                    }
                }
            }
        }

        public virtual void SubTick(TimeSpan elapsed)
        {
            ComponentEngine.SubTick(elapsed);
            Bodies.SubTick(elapsed, Camera.WorldPose.Chunk, Options.SimulationChunkCount);
        }

        public virtual void Tick(TimeSpan elapsed)
        {
            ComponentEngine.Tick(elapsed, TimeManager.Now);
            Bodies.Tick(elapsed);
        }

        public virtual void UpdateCameraChunk()
        {
            ChunkIndex cameraChunk = Camera.WorldPose.Chunk;
            if (cameraChunk != OldCameraChunk)
            {
                OldCameraChunk = cameraChunk;

                Chunks.SetCameraChunk(cameraChunk, Options.SimulationChunkCount);
                Bodies.SetCameraChunk(cameraChunk, Options.SimulationChunkCount);
            }
        }

        public virtual AvatarBase CreateAvatar(IAvatarInfo avatarInfo)
        {
            AvatarBuilder builder = new(avatarInfo)
            {
                World = this,
            };

            AvatarBase avatar = builder.Build();
            Bodies.Add(avatar);

            avatar.OnStart();

            return avatar;
        }

        public virtual void DeleteAvatar(AvatarBase avatar)
        {
            if (Avatar == avatar) Avatar = null;
            if (!Bodies.Remove(avatar))
            {
                throw new InvalidOperationException("このワールドで初期化されたアバターではありません。");
            }

            PluginLoadContext avatarContext = avatar.AvatarContext;
            avatar.Dispose();
            WorldContext.Children.Remove(avatarContext);
            avatarContext.Unload();
        }
    }
}
