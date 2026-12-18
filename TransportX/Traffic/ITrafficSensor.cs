using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Rendering;

namespace TransportX.Traffic
{
    public interface ITrafficSensor : IDebugDrawable
    {
        bool IsEnabled { get; set; }
        float MaxDistance { get; set; }

        ITrafficEntity? Target { get; }
        bool IsTargetOncoming { get; }
        float DistanceToTarget { get; }
        float StopMargin { get; }

        string? DebugName { get; set; }

        void Tick(IReadOnlyList<LanePathView> plannedRoute, TimeSpan elapsed);
    }
}
