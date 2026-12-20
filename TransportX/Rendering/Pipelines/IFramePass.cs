using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public interface IFramePass : IDisposable
    {
        void Execute(in FramePassContext context, WorldBase world);
    }
}
