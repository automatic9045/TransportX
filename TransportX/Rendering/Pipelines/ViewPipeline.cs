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
        private readonly List<PassEntry> Passes = [];

        public void Add(int order, IViewPass pass)
        {
            int insertIndex = Passes.Count;
            for (int i = 0; i < Passes.Count; i++)
            {
                if (order < Passes[i].Order)
                {
                    insertIndex = i;
                    break;
                }
            }
            Passes.Insert(insertIndex, new PassEntry(order, pass));
        }

        public bool Remove(IViewPass pass)
        {
            for (int i = 0; i < Passes.Count; i++)
            {
                if (ReferenceEquals(Passes[i].Pass, pass))
                {
                    Passes.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Execute(in ViewPassContext context, WorldBase world, int minOrder = int.MinValue, int maxOrder = int.MaxValue)
        {
            bool isFirst = true;
            for (int i = 0; i < Passes.Count; i++)
            {
                PassEntry entry = Passes[i];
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


        private readonly record struct PassEntry(int Order, IViewPass Pass);
    }
}
