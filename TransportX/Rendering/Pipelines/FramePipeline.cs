using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class FramePipeline
    {
        private readonly List<PassEntry> OffscreenPasses = [];
        private readonly List<PassEntry> PresentPasses = [];

        public void Add(RenderPhase phase, int order, IFramePass pass)
        {
            List<PassEntry> target = GetList(phase);
            int insertIndex = target.Count;
            for (int i = 0; i < target.Count; i++)
            {
                if (order < target[i].Order)
                {
                    insertIndex = i;
                    break;
                }
            }
            target.Insert(insertIndex, new PassEntry(order, pass));
        }

        public bool Remove(IFramePass pass)
        {
            return RemoveFrom(OffscreenPasses, pass) || RemoveFrom(PresentPasses, pass);
        }

        public void Execute(RenderPhase phase, in FramePassContext context, WorldBase world)
        {
            List<PassEntry> passes = GetList(phase);
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Pass.Execute(context, world);
            }
        }

        private List<PassEntry> GetList(RenderPhase phase) => phase switch
        {
            RenderPhase.Offscreen => OffscreenPasses,
            RenderPhase.Present => PresentPasses,
            _ => throw new ArgumentOutOfRangeException(nameof(phase)),
        };

        private static bool RemoveFrom(List<PassEntry> list, IFramePass pass)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i].Pass, pass))
                {
                    list.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }


        private readonly record struct PassEntry(int Order, IFramePass Pass);
    }
}
