using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Pipelines
{
    public readonly struct FrameFence
    {
        private readonly FrameFenceTracker? Tracker;
        private readonly ulong FrameId;

        public bool IsCompleted => Tracker is not null && Tracker.IsFrameCompleted(FrameId);
        public bool IsAbandoned => Tracker is not null && Tracker.IsFrameAbandoned(FrameId);

        internal FrameFence(FrameFenceTracker tracker, ulong frameId)
        {
            Tracker = tracker;
            FrameId = frameId;
        }
    }
}
