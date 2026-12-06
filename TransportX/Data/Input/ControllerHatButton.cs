using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

using TransportX.Input;

namespace TransportX.Data.Input
{
    public class ControllerHatButton : ControllerButtonBase
    {
        [XmlAttribute]
        public int HatIndex { get; set; } = 0;

        [XmlAttribute]
        public JoystickHatDirection Direction { get; set; } = JoystickHatDirection.Up;
    }
}
