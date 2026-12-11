using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Communication;

using TransportX.Scripting.Collections;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public class Head
    {
        private readonly Lighting Parent;

        public HeadLampGroup Low { get; }
        public HeadLampGroup High { get; }

        public Head(Lighting parent)
        {
            Parent = parent;

            Low = new HeadLampGroup(Parent, Parent.Source.Headlight.LowBeamLamps, "ロービーム");
            High = new HeadLampGroup(Parent, Parent.Source.Headlight.HighBeamLamps, "ハイビーム");
        }

        public Head Signal(Signal<bool> signal)
        {
            Parent.Source.Headlight.SwitchSignal = signal;
            return this;
        }

        public Head Signal(string boolSignalKey)
            => Signal(Parent.Avatar.Commander.Signals.Bool(boolSignalKey));

        public Head HighBeam(Signal<bool> signal)
        {
            Parent.Source.Headlight.HighBeamSignal = signal;
            return this;
        }

        public Head HighBeam(string boolSignalKey)
            => HighBeam(Parent.Avatar.Commander.Signals.Bool(boolSignalKey));

        public Head Passing(Signal<bool> signal)
        {
            Parent.Source.Headlight.PassingSignal = signal;
            return this;
        }

        public Head Passing(string boolSignalKey)
            => Passing(Parent.Avatar.Commander.Signals.Bool(boolSignalKey));
    }
}
