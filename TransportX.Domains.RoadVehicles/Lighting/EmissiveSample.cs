using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public readonly record struct EmissiveSample(ColorRgb Emissive, float ActiveRatio);
}
