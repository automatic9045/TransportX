using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Communication;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public class Headlight
    {
        public bool KeepLowBeamOnHighBeam { get; set; } = true;

        public Signal<bool> SwitchSignal { get; set; } = new(false);
        public Signal<bool> HighBeamSignal { get; set; } = new(false);
        public Signal<bool> PassingSignal { get; set; } = new(false);

        public List<ILamp> LowBeamLamps { get; } = [];
        public List<ILamp> HighBeamLamps { get; } = [];

        public Headlight()
        {
        }

        public void Tick(TimeSpan elapsed)
        {
            bool isOn = SwitchSignal.Value;
            bool isHighBeamSelected = HighBeamSignal.Value;
            bool isPassing = PassingSignal.Value;

            bool isLowBeam = isOn && (KeepLowBeamOnHighBeam || !isHighBeamSelected);
            bool isHighBeam = (isOn && isHighBeamSelected) || isPassing;

            for (int i = 0; i < LowBeamLamps.Count; i++)
            {
                LowBeamLamps[i].Tick(isLowBeam, elapsed);
            }

            for (int i = 0; i < HighBeamLamps.Count; i++)
            {
                HighBeamLamps[i].Tick(isHighBeam, elapsed);
            }
        }
    }
}
