using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Communication;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public class PositionLight
    {
        public Signal<bool> SwitchSignal { get; set; } = new(false);
        public List<ILamp> Lamps { get; } = [];

        public PositionLight()
        {
        }

        public void Tick(TimeSpan elapsed)
        {
            bool isLighting = SwitchSignal.Value;
            for (int i = 0; i < Lamps.Count; i++)
            {
                Lamps[i].Tick(isLighting, elapsed);
            }
        }
    }
}
