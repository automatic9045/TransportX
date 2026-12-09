using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Scripting.Commands;

namespace TransportX.Scripting.Avatars.Commands
{
    public class Lights : LightsBase
    {
        private readonly ScriptAvatar Avatar;

        internal Lights(ScriptAvatar avatar) : base(avatar.Lights, avatar.ErrorCollector)
        {
            Avatar = avatar;
        }
    }
}
