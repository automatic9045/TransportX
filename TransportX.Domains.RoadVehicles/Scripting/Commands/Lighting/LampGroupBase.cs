using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Diagnostics;
using TransportX.Rendering;
using TransportX.Spatial;

using TransportX.Extensions.Utilities;

using TransportX.Scripting;
using TransportX.Scripting.Avatars.Commands;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public abstract class LampGroupBase<TCommand>
    {
        protected readonly Lighting Parent;

        protected LampGroupBase(Lighting parent)
        {
            Parent = parent;
        }

        protected abstract TCommand CreateEmptyLamp(string key);
        public abstract TCommand AddLamp(string key, ILamp lamp);

        public TCommand AddVisibilityLamp(string key, TransformedModel model)
            => AddLamp(key, new VisibilityLamp(model));

        public TCommand AddVisibilityLamp(string key, string partKey)
        {
            return Parent.Avatar.Commander.Structure.Parts.All.GetValue(partKey, out Part part)
                ? AddVisibilityLamp(key, part.Model)
                : CreateEmptyLamp(key);
        }

        public TCommand AddEmissiveLamp(string key, EmissiveTarget target, Vector3 colorLinear, double intensity, double timeConstant)
        {
            ILamp lamp = target.CreateLamp(colorLinear * (float)intensity, (float)timeConstant);
            return AddLamp(key, lamp);
        }

        public TCommand AddEmissiveLamp(string key, string emissiveTargetKey, Vector3 colorLinear, double intensity, double timeConstant)
        {
            return Parent.EmissiveTargets.All.GetValue(emissiveTargetKey, out EmissiveTargetCommand target)
                ? AddEmissiveLamp(key, target.Target, colorLinear, intensity, timeConstant)
                : CreateEmptyLamp(key);
        }

        public TCommand AddEmissiveLamp(string key, EmissiveTarget target, string colorText, double intensity, double timeConstant)
        {
            Vector3 activeEmissive = ParseColor(colorText);
            return AddEmissiveLamp(key, target, activeEmissive, intensity, timeConstant);
        }

        public TCommand AddEmissiveLamp(string key, string emissiveTargetKey, string colorText, double intensity, double timeConstant)
        {
            Vector3 activeEmissive = ParseColor(colorText);
            return Parent.EmissiveTargets.All.GetValue(emissiveTargetKey, out EmissiveTargetCommand target)
                ? AddEmissiveLamp(key, target.Target, activeEmissive, intensity, timeConstant)
                : CreateEmptyLamp(key);
        }

        public TCommand AddEmissiveLamp(string key, TransformedModel model, string materialName, Vector3 colorLinear, double timeConstant)
        {
            EmissiveTargetCommand target = Parent.EmissiveTargets.AddAdditive($"SingleLamp_{key}_{Guid.NewGuid()}", model, materialName);
            return AddEmissiveLamp(key, target.Target, colorLinear, 1, timeConstant);
        }

        public TCommand AddEmissiveLamp(string key, TransformedModel model, string materialName, double rLinear, double gLinear, double bLinear, double timeConstant)
        {
            Vector3 activeEmissive = new Vector3((float)rLinear, (float)gLinear, (float)bLinear);
            return AddEmissiveLamp(key, model, materialName, activeEmissive, timeConstant);
        }

        public TCommand AddEmissiveLamp(string key, string partKey, string materialName, double rLinear, double gLinear, double bLinear, double timeConstant)
        {
            return Parent.Avatar.Commander.Structure.Parts.All.GetValue(partKey, out Part part)
                ? AddEmissiveLamp(key, part.Model, materialName, rLinear, gLinear, bLinear, timeConstant)
                : CreateEmptyLamp(key);
        }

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
                Parent.Avatar.ErrorCollector.Report(error);
            }
            return color.ToVector3().ToLinear();
        }
    }
}
