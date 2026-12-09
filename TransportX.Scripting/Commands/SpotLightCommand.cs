using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;

namespace TransportX.Scripting.Commands
{
    public class SpotLightCommand : LightCommandBase<SpotLight>
    {
        public static SpotLightCommand Empty(string key) => new(key, new SpotLight());


        internal SpotLightCommand(string key, SpotLight light) : base(key, light)
        {
        }
    }
}
