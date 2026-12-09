using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Audio;
using TransportX.Cameras;
using TransportX.Data;
using TransportX.Input;
using TransportX.Physics;
using TransportX.Rendering;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;

namespace TransportX.Worlds
{
    public class WorldApp : IApp
    {
        private static readonly TimeSpan TitleUpdatingTime = TimeSpan.FromSeconds(0.125);


        protected readonly IAppHost Host;

        protected readonly GraphicsHost GraphicsHost;
        protected readonly GraphicsClient GraphicsClient;
        protected readonly AudioClient AudioClient;
        protected readonly PhysicsHost PhysicsHost;

        protected readonly ViewpointSet Viewpoints;
        protected readonly IRenderer Renderer;

        protected readonly TimeManager UpdateTimeManager;
        protected readonly TimeManager RenderTimeManager;

        protected readonly WorldBase World;

        protected readonly KeyObserver ReloadKeyObserver;
        protected readonly ViewpointInput ViewpointInput;
        protected readonly DebugInput DebugInput;

        private TimeSpan TitleUpdatingAccumulator = TimeSpan.Zero;

        private TimeSpan ComputingAccumulator = TimeSpan.Zero;
        protected TimeSpan LimitComputingTime { get; set; } = TimeSpan.FromSeconds(1d / 60);

        public bool IsDisposed { get; private set; } = false;

        public WorldApp(WorldAppDependencies dependencies)
        {
            Host = dependencies.Host;

            GraphicsHost = dependencies.GraphicsHost;
            GraphicsClient = dependencies.GraphicsClient;
            AudioClient = dependencies.AudioClient;
            PhysicsHost = dependencies.PhysicsHost;

            Viewpoints = dependencies.Viewpoints;
            Renderer = dependencies.Renderer;

            UpdateTimeManager = dependencies.UpdateTimeManager;
            RenderTimeManager = dependencies.RenderTimeManager;

            World = dependencies.World;

            ReloadKeyObserver = World.InputClient.ObserveKey(Key.F5);
            ReloadKeyObserver.Pressed += keyboard =>
            {
                nint cmdHandle = SDL.AcquireGPUCommandBuffer(GraphicsHost.Device.Handle);
                if (cmdHandle != nint.Zero)
                {
                    if (SDL.WaitAndAcquireGPUSwapchainTexture(cmdHandle, GraphicsClient.Window.Handle, out nint swapchainTexture, out uint width, out uint height)
                        && swapchainTexture != nint.Zero && 0 < width && 0 < height)
                    {
                        SDL.GPUColorTargetInfo colorTarget = new()
                        {
                            Texture = swapchainTexture,
                            ClearColor = new SDL.FColor() { R = 0f, G = 0f, B = 0f, A = 1f },
                            LoadOp = SDL.GPULoadOp.Clear,
                            StoreOp = SDL.GPUStoreOp.Store,
                        };
                        GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmdHandle, [colorTarget], 1, nint.Zero));
                        SDL.EndGPURenderPass(renderPass.Handle);
                    }
                    SDL.SubmitGPUCommandBuffer(cmdHandle);
                }

                Host.RequestLoadApp(Host.CurrentReference, new WorldAppParameters(World.Info));
            };

            ViewpointInput = new ViewpointInput(World.InputClient, Viewpoints);
            DebugInput = new DebugInput(World.InputClient, World.Camera);

            Host.Platform.Window.Update += OnUpdate;
            Host.Platform.Window.Render += OnRender;

            Save save = Save.Import();
            if (save.FreeViewpointPose.HasValue)
            {
                Viewpoints.Free.Locate(save.FreeViewpointPose.Value);
            }
            else
            {
                CameraPose cameraPose = CameraPose.FromWorldPose(World.DefaultCameraPose);
                Viewpoints.Free.Locate(cameraPose);
            }

            Renderer.InitializeComponents(World.Components.Values.Concat(World.Avatar?.Components.Values ?? []).OfType<ISceneCaptureComponent>());
            World.OnStart();

            Viewpoints.Updated += () =>
            {
                World.Camera.Teleport(Viewpoints.Current.WorldPose);
                AudioClient.Reset(Viewpoints.AttachedTo is null ? Vector3.Zero : Viewpoints.AttachedTo.Velocity);
            };
            AudioClient.Reset(Vector3.Zero);
        }

        public virtual void Dispose()
        {
            Host.Platform.Window.Update -= OnUpdate;
            Host.Platform.Window.Render -= OnRender;

            ReloadKeyObserver.Dispose();
            ViewpointInput.Dispose();
            DebugInput.Dispose();

            World.Dispose();
            World.InputHost.Dispose();
            World.AudioHost.Dispose();

            PhysicsHost.Dispose();
            Renderer.Dispose();

            GraphicsClient.Dispose();
            GraphicsHost.Dispose();

            Save save = new();
            if (Viewpoints.Current is FreeViewpoint viewpoint)
            {
                WorldPose worldPose = viewpoint.WorldPose;
                save.FreeViewpointPose = new CameraPose(worldPose.Chunk, worldPose.Pose.Position, viewpoint.Angle);
            }
            save.Export();

            IsDisposed = true;
        }

        private void OnUpdate(double deltaTime)
        {
            if (IsDisposed) return;

            ViewpointInput.ClientSize = Host.Platform.Window.Size;

            UpdateTimeManager.Tick(TimeSpan.FromSeconds(deltaTime));
            TimeSpan elapsed = UpdateTimeManager.DeltaTime;

            ComputingAccumulator += elapsed;
            while (LimitComputingTime <= ComputingAccumulator)
            {
                OnSubTick(LimitComputingTime);
                ComputingAccumulator -= LimitComputingTime;
            }

            OnTick(elapsed);
        }

        private void OnRender(double deltaTime)
        {
            RenderTimeManager.Tick(TimeSpan.FromSeconds(deltaTime));

            OnRender(RenderTimeManager.DeltaTime);
        }

        protected virtual void OnSubTick(TimeSpan elapsed)
        {
            PhysicsHost.Simulation.Timestep((float)elapsed.TotalSeconds, PhysicsHost.ThreadDispatcher);
            World.SubTick(elapsed);
        }

        protected virtual void OnTick(TimeSpan elapsed)
        {
            TitleUpdatingAccumulator += elapsed;
            while (TitleUpdatingTime <= TitleUpdatingAccumulator)
            {
                string chunkText = $"({World.Camera.WorldPose.Chunk.X}, {World.Camera.WorldPose.Chunk.Z})";
                string coordText = $"({World.Camera.WorldPose.WorldPosition.X:F1}, {World.Camera.WorldPose.WorldPosition.Y:F1}, {World.Camera.WorldPose.WorldPosition.Z:F1})";
                Host.Platform.Window.Title = $"TransportX {chunkText}; {coordText} @ {RenderTimeManager.Frequency:f0} fps";

                TitleUpdatingAccumulator -= TitleUpdatingTime;
            }

            World.InputHost.Tick(elapsed);
            World.InputClient.Tick(elapsed);

            World.Tick(elapsed);

            ViewpointContext viewpointContext = ViewpointInput.Consume() with
            {
                FocusDistance = Renderer.CenterDepth,
            };
            Viewpoints.Current.Tick(elapsed, viewpointContext);
            SyncCamera();
            World.Camera.Tick(elapsed);
        }

        private void SyncCamera()
        {
            Viewpoints.AttachedTo = World.Avatar;
            World.Camera.FieldOfView = Viewpoints.Current.FieldOfView;
            World.Camera.UpdateView(Viewpoints.Current.WorldPose);

            World.UpdateCameraChunk();
        }

        protected virtual void OnRender(TimeSpan elapsed)
        {
            AudioClient.Tick(World.Camera.WorldPose, World.Camera.Velocity, elapsed);
            Renderer.Render(World.Camera, World, elapsed);
        }
    }
}
