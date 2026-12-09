using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering
{
    public abstract class Light
    {
        public virtual Vector3 Position { get; set; } = Vector3.Zero;
        public Vector3 Color { get; set; } = Vector3.One;
        public float Intensity
        {
            get;
            set => field = float.Max(0, value);
        } = 1;
        public float Range
        {
            get;
            set => field = float.Max(0, value);
        } = 10;

        public bool IsEnabled { get; set; } = true;
    }
}
