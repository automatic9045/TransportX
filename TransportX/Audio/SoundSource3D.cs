using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.Creative;

using TransportX.Mathematics;
using TransportX.Spatial;

namespace TransportX.Audio
{
    public class SoundSource3D : SoundSource, ISoundSource3D
    {
        private const int DirectFilterProperty = 0x20005; // AL_DIRECT_FILTER
        private const float CurveDistanceScaler = 50;
        private const float InnerRadius = 1;

        private static readonly (float Distance, float Gain)[] VolumeCurve = [
            (0.00f, 1.00f),
            (0.15f, 0.85f),
            (0.25f, 0.70f),
            (0.50f, 0.30f),
            (0.75f, 0.10f),
            (1.00f, 0.00f),
        ];

        private readonly Vector3LowPassFilter VelocityFilter = new(0.05f);
        private uint FilterId = 0;
        private float LastDistanceGain = 0;

        public IMovable? AttachedTo { get; set; } = null;

        public WorldPose WorldPose
        {
            get;
            set
            {
                ChunkIndex oldChunk = WorldPose.Chunk;
                field = value;
                Moved?.Invoke(this, field.Chunk - oldChunk);
            }
        } = WorldPose.Zero;
        public Vector3 Velocity { get; set; } = Vector3.Zero;
        public Vector3 AngularVelocity { get; set; } = Vector3.Zero;

        public event MovedEventHandler? Moved;

        public override float Volume
        {
            get => field;
            set
            {
                field = float.Max(0, value);
                if (SourceId != 0) AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Gain, field * LastDistanceGain);
            }
        } = 1;

        public SoundSource3D(IAudioHost audioHost, uint sourceId, float maxFrequencyRatio)
            : base(audioHost, sourceId, maxFrequencyRatio, AudioChannelType.Mono)
        {
            AudioHost.AL.SetSourceProperty(SourceId, SourceBoolean.SourceRelative, false);
            AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Gain, 0);

            if (AudioHost.EFX is not null)
            {
                FilterId = AudioHost.EFX.GenFilter();
                AudioHost.EFX.SetFilterProperty(FilterId, FilterInteger.FilterType, (int)FilterType.Lowpass);
                AudioHost.EFX.SetFilterProperty(FilterId, FilterFloat.LowpassGain, 1);
                AudioHost.EFX.SetFilterProperty(FilterId, FilterFloat.LowpassGainHF, 1);
                AudioHost.AL.SetSourceProperty(SourceId, (SourceInteger)DirectFilterProperty, (int)FilterId);
            }
        }

        public override void Dispose()
        {
            if (FilterId != 0 && AudioHost.EFX is not null)
            {
                if (SourceId != 0)
                {
                    AudioHost.AL.SetSourceProperty(SourceId, (SourceInteger)DirectFilterProperty, 0);
                }
                AudioHost.EFX.DeleteFilter(FilterId);
                FilterId = 0;
            }

            base.Dispose();
        }

        public void Tick(AudioListener listener, ChunkIndex cameraChunk, TimeSpan elapsed)
        {
            if (SourceId == 0) return;

            if (AttachedTo is not null)
            {
                WorldPose = AttachedTo.WorldPose;
                Velocity = AttachedTo.Velocity;
                AngularVelocity = AttachedTo.AngularVelocity;
            }

            Vector3 positionLH = WorldPose.Pose.Position + (WorldPose.Chunk - cameraChunk).Position;
            Vector3 velocityLH = VelocityFilter.Next(Velocity, elapsed);

            // TransportX は左手座標系 (Z前方)、OpenAL は右手座標系 (-Z前方) のため Z を反転する
            Vector3 positionRH = new(positionLH.X, positionLH.Y, -positionLH.Z);
            Vector3 velocityRH = new(velocityLH.X, velocityLH.Y, -velocityLH.Z);

            AudioHost.AL.SetSourceProperty(SourceId, SourceVector3.Position, positionRH);
            AudioHost.AL.SetSourceProperty(SourceId, SourceVector3.Velocity, velocityRH);

            float distance = Vector3.Distance(listener.Position, positionLH);
            LastDistanceGain = EvaluateVolumeCurve(distance);
            AudioHost.AL.SetSourceProperty(SourceId, SourceFloat.Gain, Volume * LastDistanceGain);

            if (FilterId != 0 && AudioHost.EFX is not null)
            {
                float t = float.Clamp(distance / CurveDistanceScaler, 0, 1);
                float gainHf = float.Lerp(1, 0.25f, t);
                AudioHost.EFX.SetFilterProperty(FilterId, FilterFloat.LowpassGainHF, gainHf);
                AudioHost.AL.SetSourceProperty(SourceId, (SourceInteger)DirectFilterProperty, (int)FilterId);
            }
        }

        private static float EvaluateVolumeCurve(float distance)
        {
            if (distance <= InnerRadius) return 1;

            float normalized = float.Clamp(distance / CurveDistanceScaler, 0, 1);
            for (int i = 0; i < VolumeCurve.Length - 1; i++)
            {
                (float d0, float g0) = VolumeCurve[i];
                (float d1, float g1) = VolumeCurve[i + 1];
                if (normalized <= d1)
                {
                    float t = (normalized - d0) / (d1 - d0);
                    return float.Lerp(g0, g1, t);
                }
            }

            return 0f;
        }
    }
}
