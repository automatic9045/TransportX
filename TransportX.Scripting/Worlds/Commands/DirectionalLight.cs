using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Diagnostics;

namespace TransportX.Scripting.Worlds.Commands
{
    public class DirectionalLight
    {
        private readonly ScriptWorld World;

        public ColorRgb Color => World.DirectionalLight.Color;
        public Vector3 Direction => World.DirectionalLight.Direction;
        public float Intensity => World.DirectionalLight.Intensity;

        internal DirectionalLight(ScriptWorld world)
        {
            World = world;
        }

        public void SetColor(ColorRgb value)
        {
            World.DirectionalLight = World.DirectionalLight with
            {
                Color = value,
            };
        }

        public void SetColor(string colorText)
        {
            if (!ColorRgb.TryParse(colorText, out ColorRgb color))
            {
                ScriptError error = new(ErrorLevel.Error, $"カラーコード '{colorText}' は無効です。");
                World.ErrorCollector.Report(error);
                color = ColorRgb.White;
            }

            SetColor(color);
        }

        public void SetDirection(Vector3 value)
        {
            World.DirectionalLight = World.DirectionalLight with
            {
                Direction = Vector3.Normalize(value),
            };
        }

        public void SetDirection(double x, double y, double z)
        {
            Vector3 direction = new((float)x, (float)y, (float)z);
            SetDirection(direction);
        }

        public void SetIntensity(double value)
        {
            World.DirectionalLight = World.DirectionalLight with
            {
                Intensity = (float)value,
            };
        }
    }
}
