using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public interface IDebugDrawable : IDrawable, IDisposable
    {
        ColorRgba DebugColor { get; set; }
    }
}
