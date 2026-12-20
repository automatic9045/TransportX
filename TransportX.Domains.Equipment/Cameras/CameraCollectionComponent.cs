using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Components;
using TransportX.Rendering;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Domains.Equipment.Cameras
{
    public class CameraCollectionComponent : IDisposableComponent, ISceneCaptureComponent
    {
        private uint RenderCount = 0;
        private ViewPipeline? ViewPipeline = null;

        public List<ISceneCaptureCamera> SceneCapture { get; } = [];

        public CameraCollectionComponent()
        {
        }

        public void Dispose()
        {
            foreach (ISceneCaptureCamera camera in SceneCapture)
            {
                camera.Dispose();
            }
        }

        public void Initialize(in RenderResourceSet resources)
        {
            ViewPipeline = resources.ViewPipeline;
        }

        public void Capture(in FramePassContext context, WorldBase world)
        {
            if (ViewPipeline is null) throw new InvalidOperationException();

            for (int i = 0; i < SceneCapture.Count; i++)
            {
                ISceneCaptureCamera camera = SceneCapture[i];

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
