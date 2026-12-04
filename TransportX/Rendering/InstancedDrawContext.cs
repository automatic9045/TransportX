using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public readonly struct InstancedDrawContext
    {
        public required DrawContext DrawContext { get; init; }
        public required int InstanceOffset { get; init; }
        public required int InstanceCount { get; init; }

        public InstancedDrawContext()
        {
        }
    }
}
