using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend
{
    public interface IRenderQueue : IInstanceCollector
    {
        void Clear();
        void Render(in DrawContext context);
    }
}
