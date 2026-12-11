using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Scripting.Collections;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public class HeadLampGroup : LampGroupBase<LampCommand>
    {
        private readonly ICollection<ILamp> SourceLamps;

        private readonly ScriptKeyedList<string, LampCommand> LampsKey;
        public IReadOnlyScriptKeyedList<string, LampCommand> Lamps => LampsKey;

        internal HeadLampGroup(Lighting parent, ICollection<ILamp> sourceLamps, string lampName) : base(parent)
        {
            SourceLamps = sourceLamps;
            LampsKey = new ScriptKeyedList<string, LampCommand>(command => command.Key, Parent.Avatar.ErrorCollector, lampName, LampCommand.Empty);
        }

        protected override LampCommand CreateEmptyLamp(string key) => LampCommand.Empty(key);

        public override LampCommand AddLamp(string key, ILamp lamp)
        {
            SourceLamps.Add(lamp);

            LampCommand command = new(key, lamp);
            LampsKey.Add(command);

            return command;
        }
    }
}
