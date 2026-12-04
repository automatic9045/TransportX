using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public interface IInstancedDrawable
    {
        void Draw(in InstancedDrawContext context);
    }
}
