using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Domains.RoadVehicles.Lighting
{
    public interface IEmissiveBlender
    {
        public static readonly IEmissiveBlender Additive = new AdditiveBlender();
        public static readonly IEmissiveBlender Max = new MaxBlender();
        public static readonly IEmissiveBlender PriorityOverride = new PriorityOverrideBlender();


        ColorRgb Blend(ColorRgb baseEmissive, ReadOnlySpan<EmissiveSample> channels);


        private sealed class AdditiveBlender : IEmissiveBlender
        {
            public ColorRgb Blend(ColorRgb baseEmissive, ReadOnlySpan<EmissiveSample> channels)
            {
                ColorRgb total = baseEmissive;
                for (int i = 0; i < channels.Length; i++)
                {
                    total += channels[i].Emissive;
                }
                return total;
            }
        }

        private sealed class MaxBlender : IEmissiveBlender
        {
            public ColorRgb Blend(ColorRgb baseEmissive, ReadOnlySpan<EmissiveSample> channels)
            {
                Vector3 max = Vector3.Zero;
                for (int i = 0; i < channels.Length; i++)
                {
                    max = Vector3.Max(max, channels[i].Emissive.Linear);
                }
                return baseEmissive + new ColorRgb(max);
            }
        }

        private sealed class PriorityOverrideBlender : IEmissiveBlender
        {
            public ColorRgb Blend(ColorRgb baseEmissive, ReadOnlySpan<EmissiveSample> channels)
            {
                ColorRgb result = ColorRgb.Black;
                for (int i = 0; i < channels.Length; i++)
                {
                    EmissiveSample state = channels[i];
                    result = result * (1 - state.ActiveRatio) + state.Emissive;
                }
                return baseEmissive + result;
            }
        }
    }
}
