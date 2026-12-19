using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Traffic;

namespace TransportX.Extensions.Traffic
{
    public interface IEntityFactory
    {
        EntitySpec Spec { get; }

        ITrafficEntity? Create(in TrafficSpawnContext context, ILanePath path, EntityDirection heading, float s);
        void Destroy(in TrafficSpawnContext context, ITrafficEntity entity);
    }
}
