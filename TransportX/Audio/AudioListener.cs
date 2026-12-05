using System.Numerics;

namespace TransportX.Audio
{
    public class AudioListener
    {
        public Vector3 Position { get; set; } = Vector3.Zero;
        public Vector3 Velocity { get; set; } = Vector3.Zero;
        public Vector3 OrientFront { get; set; } = Vector3.UnitZ;
        public Vector3 OrientTop { get; set; } = Vector3.UnitY;
    }
}
