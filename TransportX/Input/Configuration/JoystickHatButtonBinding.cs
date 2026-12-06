using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input.Configuration
{
    public class JoystickHatButtonBinding
    {
        public Guid DeviceGuid { get; }
        public int HatIndex { get; }
        public JoystickHatDirection Direction { get; }

        public JoystickHatButtonBinding(Guid deviceGuid, int hatIndex, JoystickHatDirection direction)
        {
            DeviceGuid = deviceGuid;
            HatIndex = hatIndex;
            Direction = direction;
        }
    }
}
