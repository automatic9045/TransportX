using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class ScenePass : IFramePass
    {
        private readonly RenderResourceSet Resources;

        public ScenePass(RenderResourceSet resources)
        {
            Resources = resources;
        }

        public void Dispose()
        {
        }

        public void Execute(in FramePassContext context, WorldBase world)
        {
            ViewPassContext viewPassContext = new()
            {
                Surface = context.Surface,
                OutputMode = RenderPassOutputMode.Deferred,
                ColorLoadOperation = SDL.GPULoadOp.Clear,
                ViewContext = context.ViewContext,
                Purpose = RenderPassPurpose.Main,
                Flags = RenderPassFlags.None,
                Options = context.Options,
            };
            Resources.ViewPipeline.Execute(viewPassContext, world);
        }
    }
}
