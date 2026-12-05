using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;

namespace TransportX.Audio
{
    public class SoundSource : ISoundSource
    {
        protected const float MinimumFrequencyRatio = 1f / 1024;

        protected readonly IAudioHost AudioHost;
        protected readonly float MaxFrequencyRatio;
        protected readonly AudioChannelType ChannelType;

        private bool IsDisposed = false;

        public uint SourceId { get; private set; }
        public ISoundAsset? Asset { get; private set; } = null;

        public bool IsPlaying
        {
            get
            {
                if (SourceId == 0) return false;
                AudioHost.AL.GetSourceProperty(SourceId, GetSourceInteger.SourceState, out int state);
                return state == (int)SourceState.Playing;
            }
        }

        public virtual float Volume
        {
            get => field;
            set
            {
                field = float.Max(0, value);
                if (SourceId != 0) AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Gain, field);
            }
        } = 1;

        public virtual float Pitch
        {
            get => field;
            set
            {
                field = float.Clamp(value, MinimumFrequencyRatio, MaxFrequencyRatio);
                if (SourceId != 0) AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Pitch, field);
            }
        } = 1;

        public SoundSource(IAudioHost audioHost, uint sourceId, float maxFrequencyRatio, AudioChannelType channelType)
        {
            AudioHost = audioHost;
            SourceId = sourceId;
            MaxFrequencyRatio = maxFrequencyRatio;
            ChannelType = channelType;

            AudioHost.AL.SetSourceProperty(SourceId, SourceBoolean.SourceRelative, true);
            AudioHost.AL.SetSourceProperty(SourceId, SourceVector3.Position, Vector3.Zero);
            AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Gain, Volume);
            AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Pitch, Pitch);
        }

        public virtual void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;

            if (SourceId != 0)
            {
                AudioHost.AL.SourceStop(SourceId);
                AudioHost.AL.SetSourceProperty(SourceId, SourceInteger.Buffer, 0);
                AudioHost.AL.DeleteSource(SourceId);
                SourceId = 0;
            }
            Asset = null;
        }

        public virtual void Play(ISoundAsset asset, bool loop)
        {
            if (SourceId == 0 || asset.BufferId == 0) return;
            if (IsPlaying) Stop();

            if ((int)ChannelType != asset.Channels)
            {
                throw new InvalidOperationException(
                    $"ボイスのチャンネル数 ({(int)ChannelType}ch) とアセットのチャンネル数 ({asset.Channels}ch) が一致しません。");
            }

            Asset = asset;
            AudioHost.AL.SetSourceProperty(SourceId, SourceInteger.Buffer, (int)asset.BufferId);
            AudioHost.AL.SetSourceProperty(SourceId, SourceBoolean.Looping, loop);
            AudioHost.AL.SourcePlay(SourceId);
        }

        public void Stop()
        {
            if (SourceId == 0) return;

            AudioHost.AL.SourceStop(SourceId);
            AudioHost.AL.SetSourceProperty(SourceId, SourceInteger.Buffer, 0);
            Asset = null;
        }
    }
}
