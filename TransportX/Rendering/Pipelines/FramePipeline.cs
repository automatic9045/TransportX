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
        private readonly List<PassEntry> OffscreenPassesKey = [];
        public List<PassEntry> OffscreenPasses => OffscreenPassesKey;

        private readonly List<PassEntry> PresentPassesKey = [];
        public List<PassEntry> PresentPasses => PresentPassesKey;

        public IEnumerable<T> GetPasses<T>() where T : class, IFramePass
        {
            for (int i = 0; i < OffscreenPassesKey.Count; i++)
            {
                if (OffscreenPassesKey[i].Pass is T pass) yield return pass;
            }
            for (int i = 0; i < PresentPassesKey.Count; i++)
            {
                if (PresentPassesKey[i].Pass is T pass) yield return pass;
            }
        }

        public IEnumerable<T> GetPasses<T>(RenderPhase phase) where T : class, IFramePass
        {
            List<PassEntry> passes = GetPassesKey(phase);
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i].Pass is T pass) yield return pass;
            }
        }

        public void Add(RenderPhase phase, int order, IFramePass pass)
        {
            List<PassEntry> target = GetPassesKey(phase);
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
            return RemoveFrom(OffscreenPassesKey, pass) || RemoveFrom(PresentPassesKey, pass);
        }

        public void Execute(RenderPhase phase, in FramePassContext context, WorldBase world)
        {
            List<PassEntry> passes = GetPassesKey(phase);
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Pass.Execute(context, world);
            }
        }

        public IReadOnlyList<PassEntry> GetPasses(RenderPhase phase) => GetPassesKey(phase);

        private List<PassEntry> GetPassesKey(RenderPhase phase) => phase switch
        {
            RenderPhase.Offscreen => OffscreenPassesKey,
            RenderPhase.Present => PresentPassesKey,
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


        public readonly record struct PassEntry(int Order, IFramePass Pass);
    }
}
