using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;

namespace TransportX.Scripting.Commands
{
    public class PointLightCommand : LightCommandBase<PointLight>
    {
        public static PointLightCommand Empty(string key) => new(key, new PointLight());


        internal PointLightCommand(string key, PointLight light) : base(key, light)
        {
        }
    }
}
