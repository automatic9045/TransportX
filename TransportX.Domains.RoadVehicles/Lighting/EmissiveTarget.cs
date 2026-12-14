using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public class EmissiveTarget
    {
        internal static EmissiveTarget Empty() => new(Material.Default(), IEmissiveBlender.Additive);


        private readonly ColorRgb BaseEmissive;
        private readonly List<EmissiveSample> Samples = [];

        public Material Material { get; }
        public IEmissiveBlender Blender { get; }

        public EmissiveTarget(Material material, IEmissiveBlender blender)
        {
            Material = material;
            Blender = blender;

            BaseEmissive = material.Emissive;
        }

        public ILamp CreateLamp(ColorRgb activeEmissive, float timeConstant)
        {
            int index = Samples.Count;
            Samples.Add(new EmissiveSample(ColorRgb.Black, 0));
            return new ChannelLamp(this, index, activeEmissive, timeConstant);
        }

        private void UpdateSample(int index, EmissiveSample sample)
        {
            Samples[index] = sample;
            Material.Emissive = Blender.Blend(BaseEmissive, CollectionsMarshal.AsSpan(Samples));
        }


        private sealed class ChannelLamp : ILamp
        {
            private readonly EmissiveTarget Owner;
            private readonly int Index;
            private readonly ColorRgb ActiveEmissive;
            private readonly float TimeConstantInv;

            private float ActiveRatio = 0;

            public ChannelLamp(EmissiveTarget owner, int index, ColorRgb activeEmissive, float timeConstant)
            {
                Owner = owner;
                Index = index;
                ActiveEmissive = activeEmissive;
                TimeConstantInv = timeConstant < 1e-6f ? 1e6f : 1 / timeConstant;
            }

            public void Tick(bool isLighting, TimeSpan elapsed)
            {
                float target = isLighting ? 1 : 0;
                float nextRatio = float.Clamp(ActiveRatio + TimeConstantInv * (target - ActiveRatio) * (float)elapsed.TotalSeconds, 0, 1);

                if (nextRatio == ActiveRatio) return;

                ActiveRatio = nextRatio;
                Owner.UpdateSample(Index, new EmissiveSample(ActiveEmissive * ActiveRatio, ActiveRatio));
            }

            public void Reset()
            {
                if (ActiveRatio == 0) return;

                ActiveRatio = 0;
                Owner.UpdateSample(Index, new EmissiveSample(ColorRgb.Black, 0));
            }
        }
    }
}
