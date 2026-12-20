using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Components;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Domains.Equipment.Cameras
{
    public class CameraCollectionComponent : IStartableComponent, IDisposableComponent
    {
        private readonly IRenderer Renderer;
        private SceneCapturePass? CapturePass = null;

        public List<ISceneCaptureCamera> SceneCapture { get; } = [];

        public CameraCollectionComponent(IRenderer renderer)
        {
            Renderer = renderer;
        }

        public void Dispose()
        {
            if (CapturePass is not null)
            {
                if (Renderer is IPipelineRenderer pipelineRenderer)
                {
                    pipelineRenderer.FramePipeline.Remove(CapturePass);
                }
                CapturePass.Dispose();
                CapturePass = null;
            }

            foreach (ISceneCaptureCamera camera in SceneCapture)
            {
                camera.Dispose();
            }
        }

        public void OnStart()
        {
            if (CapturePass is not null) return;

            if (Renderer is IPipelineRenderer pipelineRenderer)
            {
                CapturePass = new SceneCapturePass(pipelineRenderer.ViewPipeline, SceneCapture);
                pipelineRenderer.FramePipeline.Add(RenderPhase.Offscreen, StandardPassOrder.Frame.Offscreen.IBL - 100, CapturePass);
            }
        }


        private class SceneCapturePass : IFramePass
        {
            private readonly ViewPipeline ViewPipeline;
            private readonly IReadOnlyList<ISceneCaptureCamera> Cameras;
            private uint RenderCount = 0;

            public SceneCapturePass(ViewPipeline viewPipeline, IReadOnlyList<ISceneCaptureCamera> cameras)
            {
                ViewPipeline = viewPipeline;
                Cameras = cameras;
            }

            public void Dispose()
            {
            }

            public void Execute(in FramePassContext context, WorldBase world)
            {
                for (int i = 0; i < Cameras.Count; i++)
                {
                    ISceneCaptureCamera camera = Cameras[i];

                    float maxScreenRatio = camera.MaxScreenRatio.Consume(0);
                    int interval = maxScreenRatio switch
                    {
                        float x when 0.1f < x => 3,
                        float x when 0.04f < x => 6,
                        float x when 0.02f < x => 12,
                        float x when 0.015f < x => 15,
                        _ => 0,
                    };
                    if (interval == 0 || (interval != 1 && RenderCount % interval != i % interval)) continue;

                    ViewContext viewContext = camera.CreateViewContext(context.ViewContext);
                    ViewPassContext captureContext = new()
                    {
                        Surface = camera.Surface,
                        OutputMode = RenderPassOutputMode.Forward,
                        ColorLoadOperation = SDL.GPULoadOp.Clear,
                        ViewContext = viewContext,
                        Purpose = ISceneCaptureCamera.Purpose,
                        Flags = camera.RenderFlags,
                        Options = context.Options,
                    };
                    ViewPipeline.Execute(captureContext, world);
                }

                RenderCount = unchecked(RenderCount + 1);
            }
        }
    }
}
