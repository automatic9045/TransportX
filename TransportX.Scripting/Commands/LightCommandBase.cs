using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;

namespace TransportX.Scripting.Commands
{
    public abstract class LightCommandBase<T> where T : Light
    {
        public string Key { get; }
        public T Light { get; }

        private protected LightCommandBase(string key, T light)
        {
            Key = key;
            Light = light;
        }
    }
}
