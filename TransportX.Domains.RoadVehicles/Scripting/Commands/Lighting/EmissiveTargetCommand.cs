using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public class EmissiveTargetCommand
    {
        public static EmissiveTargetCommand Empty(string key) => new(key, EmissiveTarget.Empty());


        public string Key { get; }
        public EmissiveTarget Target { get; }

        internal EmissiveTargetCommand(string key, EmissiveTarget target)
        {
            Key = key;
            Target = target;
        }
    }
}
