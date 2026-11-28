using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public interface IInstanceCollector
    {
        void Submit(IInstancedDrawable target, in Matrix4x4 world);
    }
}
