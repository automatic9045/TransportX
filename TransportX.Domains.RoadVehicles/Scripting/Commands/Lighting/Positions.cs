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
    public class Positions : LampGroupBase<LampCommand>
    {
        private readonly List<ILamp> SourceLamps;

        private readonly ScriptKeyedList<string, LampCommand> LampsKey;
        public IReadOnlyScriptKeyedList<string, LampCommand> Lamps => LampsKey;

        internal Positions(Lighting parent) : base(parent)
        {
            SourceLamps = Parent.Source.PositionLight.Lamps;
            LampsKey = new ScriptKeyedList<string, LampCommand>(command => command.Key, Parent.Avatar.ErrorCollector, "ポジションランプ", LampCommand.Empty);
        }

        protected override LampCommand CreateEmptyLamp(string key) => LampCommand.Empty(key);

        public override LampCommand AddLamp(string key, ILamp lamp)
        {
            SourceLamps.Add(lamp);

            LampCommand command = new(key, lamp);
            LampsKey.Add(command);

            return command;
        }

        public Positions Signal(Signal<bool> signal)
        {
            Parent.Source.PositionLight.SwitchSignal = signal;
            return this;
        }

        public Positions Signal(string boolSignalKey)
            => Signal(Parent.Avatar.Commander.Signals.Bool(boolSignalKey));
    }
}
