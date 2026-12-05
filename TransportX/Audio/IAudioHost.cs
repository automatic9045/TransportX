using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.Creative;

namespace TransportX.Audio
{
    public interface IAudioHost : IDisposable
    {
        AL AL { get; }
        ALContext ALC { get; }
        EffectExtension? EFX { get; }

        ISoundSource CreateSoundSource(float maxFrequencyRatio, AudioChannelType channelType = AudioChannelType.Stereo);
        ISoundSource3D CreateSoundSource3D(float maxFrequencyRatio);
    }
}
