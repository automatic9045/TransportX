using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input.Configuration
{
    public class JoystickHatAxisBinding
    {
        public Guid DeviceGuid { get; }
        public int HatIndex { get; }
        public JoystickHatAxisType AxisType { get; }

        public int RawMin { get; init; } = 0;
        public int RawNeutral { get; init; } = 0;
        public int RawMax { get; init; } = 0;
        public bool IsInverted { get; init; } = false;

        public JoystickHatAxisBinding(Guid deviceGuid, int hatIndex, JoystickHatAxisType axisType)
        {
            DeviceGuid = deviceGuid;
            HatIndex = hatIndex;
            AxisType = axisType;
        }
    }
}
