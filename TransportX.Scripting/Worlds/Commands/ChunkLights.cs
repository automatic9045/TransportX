using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Spatial;

using TransportX.Scripting.Commands;

namespace TransportX.Scripting.Worlds.Commands
{
    public class ChunkLights : LightsBase
    {
        private readonly ScriptWorld World;
        private readonly Chunk Target;

        internal ChunkLights(ScriptWorld world, Chunk target) : base(target.Lights, world.ErrorCollector)
        {
            World = world;
            Target = target;
        }
    }
}
