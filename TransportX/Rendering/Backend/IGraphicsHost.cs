using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public interface IGraphicsHost : IDisposable
    {
        GPUDevice Device { get; }

        event EventHandler? Disposing;
    }
}
