using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Pipelines
{
    public interface IPipelineRenderer : IRenderer
    {
        RenderResourceSet Resources { get; }
        FramePipeline FramePipeline { get; }
        ViewPipeline ViewPipeline { get; }
    }
}
