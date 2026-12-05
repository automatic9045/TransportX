using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.Creative;

namespace TransportX.Audio
{
    public unsafe class AudioHost : IAudioHost
    {
        private Device* Device;
        private Context* Context;
        private bool IsDisposed = false;

        public AL AL { get; }
        public ALContext ALC { get; }
        public EffectExtension? EFX { get; }

        public AudioHost()
        {
            ALC = ALContext.GetApi(true);
            AL = AL.GetApi(true);

            Device = ALC.OpenDevice(string.Empty);
            if (Device is null)
            {
                throw new InvalidOperationException("OpenAL オーディオデバイスを開けませんでした。");
            }

            Context = ALC.CreateContext(Device, null);
            if (Context is null)
            {
                ALC.CloseDevice(Device);
                Device = null;
                throw new InvalidOperationException("OpenAL コンテキストを作成できませんでした。");
            }

            ALC.MakeContextCurrent(Context);

            if (AL.TryGetExtension(out EffectExtension efx))
            {
                EFX = efx;
            }

            AL.DistanceModel(DistanceModel.None);
            AL.SetListenerProperty(ListenerFloat.Gain, 1);
            AL.DopplerFactor(1);
            AL.SpeedOfSound(343.3f);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;

            ALC.MakeContextCurrent(null);

            if (Context is not null)
            {
                ALC.DestroyContext(Context);
                Context = null;
            }

            if (Device is not null)
            {
                ALC.CloseDevice(Device);
                Device = null;
            }

            EFX?.Dispose();
            AL.Dispose();
            ALC.Dispose();
        }

        public ISoundSource CreateSoundSource(float maxFrequencyRatio, AudioChannelType channelType = AudioChannelType.Stereo)
        {
            uint sourceId = AL.GenSource();
            return new SoundSource(this, sourceId, maxFrequencyRatio, channelType);
        }

        public ISoundSource3D CreateSoundSource3D(float maxFrequencyRatio)
        {
            uint sourceId = AL.GenSource();
            return new SoundSource3D(this, sourceId, maxFrequencyRatio);
        }
    }
}
