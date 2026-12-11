using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Communication;
using TransportX.Components;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public class LightingComponent : ITickableComponent
    {
        public Headlight Headlight { get; }
        public PositionLight PositionLight { get; }
        public Blinker Blinker { get; }
        public BrakeLight BrakeLight { get; }

        public LightingComponent()
        {
            Headlight = new Headlight();
            PositionLight = new PositionLight();
            Blinker = new Blinker();
            BrakeLight = new BrakeLight();
        }

        public void Tick(TimeSpan elapsed, DateTime now)
        {
            Headlight.Tick(elapsed);
            PositionLight.Tick(elapsed);
            Blinker.Tick(elapsed);
            BrakeLight.Tick(elapsed);
        }
    }
}
