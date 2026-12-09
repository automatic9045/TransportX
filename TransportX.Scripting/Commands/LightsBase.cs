using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Diagnostics;
using TransportX.Rendering;

using TransportX.Extensions.Utilities;

using TransportX.Scripting.Collections;

namespace TransportX.Scripting.Commands
{
    public abstract class LightsBase
    {
        private readonly ICollection<Light> LightsSource;
        private readonly IErrorCollector ErrorCollector;

        private readonly ScriptKeyedList<string, PointLightCommand> PointLightsKey;
        public IReadOnlyScriptKeyedList<string, PointLightCommand> PointLights => PointLightsKey;

        private readonly ScriptKeyedList<string, SpotLightCommand> SpotLightsKey;
        public IReadOnlyScriptKeyedList<string, SpotLightCommand> SpotLights => SpotLightsKey;

        private protected LightsBase(ICollection<Light> lightsSource, IErrorCollector errorCollector)
        {
            LightsSource = lightsSource;
            ErrorCollector = errorCollector;

            PointLightsKey = new ScriptKeyedList<string, PointLightCommand>(light => light.Key, ErrorCollector, "点光源", PointLightCommand.Empty);
            SpotLightsKey = new ScriptKeyedList<string, SpotLightCommand>(light => light.Key, ErrorCollector, "スポットライト", SpotLightCommand.Empty);
        }

        public PointLightCommand AddPoint(string key, Vector3 position, Vector3 colorLinear, double intensity, double range)
        {
            PointLight light = new()
            {
                Position = position,
                Color = colorLinear,
                Intensity = (float)intensity,
                Range = (float)range,
            };
            LightsSource.Add(light);

            PointLightCommand command = new(key, light);
            PointLightsKey.Add(command);
            return command;
        }

        public PointLightCommand AddPoint(string key, Vector3 position, string colorText, double intensity, double range)
            => AddPoint(key, position, ParseColor(colorText), (float)intensity, range);

        public PointLightCommand AddPoint(string key, double x, double y, double z, Vector3 colorLinear, double intensity, double range)
            => AddPoint(key, new Vector3((float)x, (float)y, (float)z), colorLinear, intensity, range);

        public PointLightCommand AddPoint(string key, double x, double y, double z, string colorText, double intensity, double range)
        {
            return AddPoint(key, x, y, z, ParseColor(colorText), (float)intensity, range);
        }

        public PointLightCommand AddPoint(Vector3 position, Vector3 colorLinear, double intensity, double range)
            => AddPoint(Guid.NewGuid().ToString(), position, colorLinear, intensity, range);
        public PointLightCommand AddPoint(Vector3 position, string colorText, double intensity, double range)
            => AddPoint(Guid.NewGuid().ToString(), position, colorText, intensity, range);
        public PointLightCommand AddPoint(double x, double y, double z, Vector3 colorLinear, double intensity, double range)
            => AddPoint(Guid.NewGuid().ToString(), x, y, z, colorLinear, intensity, range);
        public PointLightCommand AddPoint(double x, double y, double z, string colorText, double intensity, double range)
            => AddPoint(Guid.NewGuid().ToString(), x, y, z, colorText, intensity, range);

        public SpotLightCommand AddSpot(string key, Pose pose, Vector3 colorLinear, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
        {
            SpotLight light = new()
            {
                Pose = pose,
                Color = colorLinear,
                Intensity = (float)intensity,
                Range = (float)range,
                InnerConeAngle = float.DegreesToRadians((float)innerConeDegrees),
                OuterConeAngle = float.DegreesToRadians((float)outerConeDegrees),
            };
            LightsSource.Add(light);

            SpotLightCommand command = new(key, light);
            SpotLightsKey.Add(command);
            return command;
        }

        public SpotLightCommand AddSpot(string key, Pose pose, string colorText, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
            => AddSpot(key, pose, ParseColor(colorText), (float)intensity, range, innerConeDegrees, outerConeDegrees);

        public SpotLightCommand AddSpot(string key, double x, double y, double z, double rotationX, double rotationY, double rotationZ,
            Vector3 colorLinear, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
        {
            SixDoF position = SixDoF.FromDegrees((float)x, (float)y, (float)z, (float)rotationX, (float)rotationY, (float)rotationZ);
            return AddSpot(key, position.ToPose(), colorLinear, intensity, range, innerConeDegrees, outerConeDegrees);
        }

        public SpotLightCommand AddSpot(string key, double x, double y, double z, double rotationX, double rotationY, double rotationZ,
            string colorText, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
        {
            SixDoF position = SixDoF.FromDegrees((float)x, (float)y, (float)z, (float)rotationX, (float)rotationY, (float)rotationZ);
            return AddSpot(key, position.ToPose(), ParseColor(colorText), (float)intensity, range, innerConeDegrees, outerConeDegrees);
        }

        public SpotLightCommand AddSpot(Pose pose, Vector3 colorLinear, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
            => AddSpot(Guid.NewGuid().ToString(), pose, colorLinear, intensity, range, innerConeDegrees, outerConeDegrees);
        public SpotLightCommand AddSpot(Pose pose, string colorText, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
            => AddSpot(Guid.NewGuid().ToString(), pose, colorText, intensity, range, innerConeDegrees, outerConeDegrees);
        public SpotLightCommand AddSpot(double x, double y, double z, double rotationX, double rotationY, double rotationZ,
            Vector3 colorLinear, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
            => AddSpot(Guid.NewGuid().ToString(), x, y, z, rotationX, rotationY, rotationZ, colorLinear, intensity, range, innerConeDegrees, outerConeDegrees);
        public SpotLightCommand AddSpot(double x, double y, double z, double rotationX, double rotationY, double rotationZ,
            string colorText, double intensity, double range, double innerConeDegrees = 30, double outerConeDegrees = 45)
            => AddSpot(Guid.NewGuid().ToString(), x, y, z, rotationX, rotationY, rotationZ, colorText, intensity, range, innerConeDegrees, outerConeDegrees);

        private Vector3 ParseColor(string colorText)
        {
            Color color = Color.White;
            try
            {
                color = ColorTranslator.FromHtml(colorText);
            }
            catch
            {
                ScriptError error = new(ErrorLevel.Error, $"カラーコード '{colorText}' は無効です。");
                ErrorCollector.Report(error);
            }
            return color.ToVector3().ToLinear();
        }
    }
}
