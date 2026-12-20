using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class ViewPipeline
    {
        private readonly List<PassEntry> PassesKey = [];
        public IReadOnlyList<PassEntry> Passes => PassesKey;

        public IEnumerable<T> GetPasses<T>() where T : class, IViewPass
        {
            for (int i = 0; i < PassesKey.Count; i++)
            {
                if (PassesKey[i].Pass is T pass) yield return pass;
            }
        }

        public void Add(int order, IViewPass pass)
        {
            int insertIndex = PassesKey.Count;
            for (int i = 0; i < PassesKey.Count; i++)
            {
                if (order < PassesKey[i].Order)
                {
                    insertIndex = i;
                    break;
                }
            }
            PassesKey.Insert(insertIndex, new PassEntry(order, pass));
        }

        public bool Remove(IViewPass pass)
        {
            for (int i = 0; i < PassesKey.Count; i++)
            {
                if (ReferenceEquals(PassesKey[i].Pass, pass))
                {
                    PassesKey.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Execute(in ViewPassContext context, WorldBase world, int minOrder = int.MinValue, int maxOrder = int.MaxValue)
        {
            bool isFirst = true;
            for (int i = 0; i < PassesKey.Count; i++)
            {
                PassEntry entry = PassesKey[i];
                if (entry.Order < minOrder) continue;
                if (maxOrder < entry.Order) break;

                ViewPassContext passContext = context with
                {
                    ColorLoadOperation = isFirst ? SDL.GPULoadOp.Clear : SDL.GPULoadOp.Load,
                };
                entry.Pass.Execute(passContext, world);
                isFirst = false;
            }
        }


        public readonly record struct PassEntry(int Order, IViewPass Pass);
    }
}
