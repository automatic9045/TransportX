using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Mathematics;

namespace TransportX.Rendering
{
    public interface IModel : IDisposable
    {
        BoundingBox BoundingBox { get; }
        public string? DebugName { get; set; }

        void Submit(IInstanceCollector collector, in Matrix4x4 world);
    }
}
