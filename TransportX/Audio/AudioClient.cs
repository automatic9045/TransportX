using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;

using TransportX.Mathematics;
using TransportX.Spatial;

namespace TransportX.Audio
{
    public class AudioClient : IAudioClient
    {
        private readonly IAudioHost AudioHost;
        private readonly Vector3LowPassFilter VelocityFilter = new(0.05f);

        public AudioListener Listener { get; } = new();

        public AudioClient(IAudioHost audioHost)
        {
            AudioHost = audioHost;
        }

        public void Reset(Vector3 velocity)
        {
            VelocityFilter.Reset(velocity);
            Listener.Velocity = velocity;
            ApplyListenerToOpenAL();
        }

        public void Tick(WorldPose worldPose, Vector3 velocity, TimeSpan elapsed)
        {
            Listener.OrientFront = worldPose.Pose.Direction;
            Listener.OrientTop = worldPose.Pose.Up;
            Listener.Position = worldPose.Pose.Position;
            Listener.Velocity = VelocityFilter.Next(velocity, elapsed);

            ApplyListenerToOpenAL();
        }

        private unsafe void ApplyListenerToOpenAL()
        {
            // TransportX は左手座標系 (Z前方)、OpenAL は右手座標系 (-Z前方) のため Z を反転する
            Vector3 position = new(Listener.Position.X, Listener.Position.Y, -Listener.Position.Z);
            Vector3 velocity = new(Listener.Velocity.X, Listener.Velocity.Y, -Listener.Velocity.Z);
            float* orientation = stackalloc float[6]
            {
                Listener.OrientFront.X, Listener.OrientFront.Y, -Listener.OrientFront.Z,
                Listener.OrientTop.X,   Listener.OrientTop.Y,   -Listener.OrientTop.Z,
            };

            AudioHost.AL.SetListenerProperty(ListenerVector3.Position, position);
            AudioHost.AL.SetListenerProperty(ListenerVector3.Velocity, velocity);
            AudioHost.AL.SetListenerProperty(ListenerFloatArray.Orientation, orientation);
        }
    }
}
