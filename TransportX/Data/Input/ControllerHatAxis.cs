using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

using TransportX.Input;

namespace TransportX.Data.Input
{
    public class ControllerHatAxis : ControllerAxisBase
    {
        [XmlAttribute]
        public int HatIndex { get; set; } = 0;

        [XmlAttribute]
        public JoystickHatAxisType AxisType { get; set; } = JoystickHatAxisType.X;
    }
}
