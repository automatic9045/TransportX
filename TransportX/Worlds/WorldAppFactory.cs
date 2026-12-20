using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Audio;
using TransportX.Cameras;
using TransportX.Data;
using TransportX.Dependency;
using TransportX.Diagnostics;
using TransportX.Input;
using TransportX.Input.Configuration;
using TransportX.Physics;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Rendering.Pipelines;

namespace TransportX.Worlds
{
    public class WorldAppFactory : IAppFactory<WorldAppParameters>
    {
        public IApp Create(IAppHost host, IAppParameters parameters)
        {
            if (parameters is not WorldAppParameters worldParameters)
            {
                throw new ArgumentException($"{nameof(parameters)} は {nameof(WorldAppParameters)} でなければなりません。", nameof(parameters));
            }

            return Create(host, worldParameters);
        }

        public IApp Create(IAppHost host, WorldAppParameters parameters)
        {
            IWindow window = host.Platform.Window;

            ErrorCollector errorCollector = new(host.Platform.Window);
            Config config = Config.Import(errorCollector);

            GraphicsHost graphicsHost = new();
            GraphicsClient graphicsClient = new(graphicsHost, window);

            nint cmdHandle = SDL.AcquireGPUCommandBuffer(graphicsHost.Device.Handle);
            if (cmdHandle != nint.Zero)
            {
                if (SDL.WaitAndAcquireGPUSwapchainTexture(cmdHandle, window.Handle, out nint swapchainTextureHandle, out uint width, out uint height)
                    && swapchainTextureHandle != nint.Zero && 0 < width && 0 < height)
                {
                    GPUSwapchainTexture swapchainTexture = new(swapchainTextureHandle);
                    SDL.GPUColorTargetInfo colorTarget = new()
                    {
                        Texture = swapchainTexture.Handle,
                        ClearColor = new SDL.FColor() { R = 0f, G = 0f, B = 0f, A = 1f },
                        LoadOp = SDL.GPULoadOp.Clear,
                        StoreOp = SDL.GPUStoreOp.Store,
                    };
                    GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmdHandle, [colorTarget], 1, nint.Zero));
                    SDL.EndGPURenderPass(renderPass.Handle);
                }
                SDL.SubmitGPUCommandBuffer(cmdHandle);
            }

            AudioHost audioHost = new();
            AudioClient audioClient = new(audioHost);

            InputHost inputHost = new(window);
            InputClient inputClient = InputClientFactory.Create(inputHost, config.Input, errorCollector);

            PhysicsHost physicsHost = PhysicsHost.Create();

            WorldOptions worldOptions = new()
            {
                SimulationChunkCount = config.SimulationChunkCount,
                IsDebugMode = config.IsDebugMode,
            };

            TimeManager updateTimeManager = new();
            TimeManager renderTimeManager = new();

            Camera camera = new();

            RendererOptions rendererOptions = new()
            {
                MaxAnisotropy = config.MaxAnisotropy,
                DrawChunkCount = config.DrawChunkCount,
                ShadowOptions = new ShadowOptions()
                {
                    DrawChunkCount = config.ShadowDrawChunkCount,
                    Resolution = config.ShadowResolution,
                },
            };
            Renderer renderer = new(host.Platform, graphicsHost, graphicsClient, rendererOptions);

            WorldBuilder worldBuilder = new(parameters.WorldInfo)
            {
                Platform = host.Platform,
                GraphicsHost = graphicsHost,
                GraphicsClient = graphicsClient,
                AudioHost = audioHost,
                AudioClient = audioClient,
                InputHost = inputHost,
                InputClient = inputClient,
                PhysicsHost = physicsHost,
                Renderer = renderer,
                Options = worldOptions,
                ErrorCollector = errorCollector,
                AppContext = host.Context,
                TimeManager = updateTimeManager,
                Camera = camera,
            };
            WorldBase world = worldBuilder.Build();

            if (errorCollector.HasFatalError)
            {
                PluginLoadContext worldContext = world.WorldContext;
                world.Dispose();
                host.Context.Children.Remove(worldContext);
                worldContext.Unload();

                world = new EmptyWorld(worldBuilder);
            }

            WorldAppDependencies info = new()
            {
                Host = host,
                GraphicsHost = graphicsHost,
                GraphicsClient = graphicsClient,
                AudioClient = audioClient,
                PhysicsHost = physicsHost,
                Viewpoints = new ViewpointSet(),
                Renderer = renderer,
                UpdateTimeManager = updateTimeManager,
                RenderTimeManager = renderTimeManager,
                World = world,
            };
            return new WorldApp(info);
        }
    }
}
