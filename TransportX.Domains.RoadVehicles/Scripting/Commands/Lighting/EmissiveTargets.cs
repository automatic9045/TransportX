using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Diagnostics;
using TransportX.Rendering;
using TransportX.Spatial;

using TransportX.Scripting;
using TransportX.Scripting.Avatars.Commands;
using TransportX.Scripting.Collections;

using TransportX.Domains.RoadVehicles.Lighting;

namespace TransportX.Domains.RoadVehicles.Scripting.Commands.Lighting
{
    public class EmissiveTargets
    {
        private readonly Lighting Parent;

        private readonly HashSet<ModelMaterialReference> EmissiveTargetMaterials = [];

        private readonly ScriptKeyedList<string, EmissiveTargetCommand> AllKey;
        public IReadOnlyScriptKeyedList<string, EmissiveTargetCommand> All => AllKey;

        internal EmissiveTargets(Lighting parent)
        {
            Parent = parent;

            AllKey = new ScriptKeyedList<string, EmissiveTargetCommand>(
                command => command.Key, Parent.Avatar.ErrorCollector, "発光ターゲット", EmissiveTargetCommand.Empty);
        }

        public EmissiveTargetCommand Add(string key, TransformedModel model, string materialName, IEmissiveBlender blender)
        {
            if (!AsMeshModel(model.Resource.Model, out IMeshModel? baseModel)) return EmissiveTargetCommand.Empty(key);

            Material? targetMaterial = baseModel.FindMaterial(materialName);
            if (targetMaterial is null)
            {
                ScriptError error = new(ErrorLevel.Error, $"材質 '{materialName}' がモデル内に見つかりません。");
                Parent.Avatar.ErrorCollector.Report(error);
                return EmissiveTargetCommand.Empty(key);
            }

            ModelMaterialReference materialRef = new(model, materialName);
            if (!EmissiveTargetMaterials.Add(materialRef))
            {
                ScriptError error = new(ErrorLevel.Error,
                    $"材質 '{materialName}' は既に別の発光ターゲットで登録されています。同一材質を対象に複数の発光ターゲットを作成することはできません。");
                Parent.Avatar.ErrorCollector.Report(error);
                return EmissiveTargetCommand.Empty(key);
            }

            Material newMaterial = targetMaterial.Clone();
            Dictionary<Material, Material> materialOverrides = new()
            {
                { targetMaterial, newMaterial },
            };
            MaterialOverriddenModel newModel = new(baseModel, materialOverrides);

            model.Resource = model.Resource with
            {
                Model = newModel,
            };

            EmissiveTarget target = new(newMaterial, blender);
            EmissiveTargetCommand command = new(key, target);
            AllKey.Add(command);

            return command;
        }

        public EmissiveTargetCommand AddAdditive(string key, TransformedModel model, string materialName)
            => Add(key, model, materialName, IEmissiveBlender.Additive);

        public EmissiveTargetCommand AddMax(string key, TransformedModel model, string materialName)
            => Add(key, model, materialName, IEmissiveBlender.Max);

        public EmissiveTargetCommand AddPriorityOverride(string key, TransformedModel model, string materialName)
            => Add(key, model, materialName, IEmissiveBlender.PriorityOverride);

        public EmissiveTargetCommand Add(string key, string partKey, string materialName, IEmissiveBlender blender)
        {
            return Parent.Avatar.Commander.Structure.Parts.All.GetValue(partKey, out Part part)
                ? Add(key, part.Model, materialName, blender)
                : EmissiveTargetCommand.Empty(key);
        }

        public EmissiveTargetCommand AddAdditive(string key, string partKey, string materialName)
            => Add(key, partKey, materialName, IEmissiveBlender.Additive);

        public EmissiveTargetCommand AddMax(string key, string partKey, string materialName)
            => Add(key, partKey, materialName, IEmissiveBlender.Max);

        public EmissiveTargetCommand AddPriorityOverride(string key, string partKey, string materialName)
            => Add(key, partKey, materialName, IEmissiveBlender.PriorityOverride);

        private bool AsMeshModel(IModel model, [MaybeNullWhen(false)] out IMeshModel meshModel)
        {
            meshModel = model as IMeshModel;
            if (meshModel is null)
            {
                ScriptError error = new(ErrorLevel.Error, $"非対応のモデルが指定されました。モデルが {nameof(IMeshModel)} を実装している必要があります。");
                Parent.Avatar.ErrorCollector.Report(error);
                return false;
            }

            return true;
        }


        private readonly record struct ModelMaterialReference(TransformedModel Model, string MaterialName);
    }
}
