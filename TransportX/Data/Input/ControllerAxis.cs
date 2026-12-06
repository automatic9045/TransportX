using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace TransportX.Data.Input
{
    public class ControllerAxis : ControllerAxisBase
    {
        [XmlAttribute]
        public int AxisIndex { get; set; }
    }
}
