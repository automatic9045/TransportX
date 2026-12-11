using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Components;

using TransportX.Scripting;
using TransportX.Scripting.Avatars;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public class Lighting : IAvatarInstantiable<Lighting>, IComponentCommand
    {
        internal ScriptAvatar Avatar { get; }

        public LightingComponent Source { get; }
        IComponent IComponentCommand.Source => Source;

        public EmissiveTargets EmissiveTargets { get; }

        public Head Head { get; }
        public Positions Positions { get; }
        public Blinkers Blinkers { get; }
        public Brakes Brakes { get; }

        public Lighting(ScriptAvatar avatar)
        {
            Avatar = avatar;
            Source = new LightingComponent();

            EmissiveTargets = new EmissiveTargets(this);

            Head = new Head(this);
            Positions = new Positions(this);
            Blinkers = new Blinkers(this);
            Brakes = new Brakes(this);
        }

        public static Lighting Create(ScriptAvatar avatar) => new(avatar);
    }
}
