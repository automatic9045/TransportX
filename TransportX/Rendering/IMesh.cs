using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Mathematics;

namespace TransportX.Rendering
{
    public interface IMesh : IDisposable
    {
        string Name { get; }
        BoundingBox BoundingBox { get; }
        Material Material { get; }
        string? DebugName { get; set; }

        void Draw(in InstancedDrawContext context, Material renderMaterial);
        void Draw(in InstancedDrawContext context);
    }
}
