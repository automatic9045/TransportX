using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public interface IViewPass : IDisposable
    {
        void Execute(in ViewPassContext context, WorldBase world);
    }
}
