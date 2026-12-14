using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Mathematics;
using TransportX.Network;
using TransportX.Physics;
using TransportX.Rendering;
using TransportX.Rendering.Backend;
using TransportX.Spatial;

namespace TransportX.Extensions.Network.Elements
{
    public abstract class SplineBase : NetworkEdge, IPoseCurve
    {
        private static readonly IReadOnlyList<ColorRgba> DebugColors =
            [ColorRgba.FromSrgb(0, 0, 1), ColorRgba.FromSrgb(0, 0.75f, 1), ColorRgba.FromSrgb(0, 0.375f, 1), ColorRgba.FromSrgb(0, 0, 0.625f)];
        private static int DebugColorIndex = 0;


        private readonly List<TransformedModel> ModelsKey = [];
        public override IReadOnlyList<TransformedModel> Models => ModelsKey;

        public abstract float Length { get; }

        public SplineBase(WorldPose worldPose) : base(worldPose)
        {
        }

        public abstract Pose GetPose(float s);

        public void PutProps(IGraphicsHost graphicsHost, IPhysicsHost physicsHost, IEnumerable<SplineProp> props)
        {
            Dictionary<ColliderMaterial, List<StaticTransformedModelTemplate>> modelsToMerge = [];
            foreach (SplineProp prop in props)
            {
                IEnumerable<TransformedModelTemplate> templates = prop.Build(physicsHost, this);
                foreach (TransformedModelTemplate template in templates)
                {
                    if (template is StaticTransformedModelTemplate staticTemplate && staticTemplate.CanMerge)
                    {
                        if (!modelsToMerge.TryGetValue(staticTemplate.Collider.Material, out List<StaticTransformedModelTemplate>? models))
                        {
                            models = [];
                            modelsToMerge.Add(staticTemplate.Collider.Material, models);
                        }

                        StaticTransformedModelTemplate compiled = new(physicsHost, staticTemplate.Resource, staticTemplate.Pose * WorldPose.Pose);
                        models.Add(compiled);
                    }
                    else
                    {
                        TransformedModel model = template.Build(pose => pose * WorldPose.Pose);
                        ModelsKey.Add(model);
                    }
                }
            }

            foreach (List<StaticTransformedModelTemplate> models in modelsToMerge.Values)
            {
                MergedStaticTransformedModel mergedModel = MergedStaticTransformedModel.Create(physicsHost, models);

                mergedModel.Collider.CreateDebugModel(graphicsHost);
                mergedModel.Collider.DebugModel.Color = DebugColors[DebugColorIndex++];
                if (DebugColorIndex == DebugColors.Count) DebugColorIndex = 0;

                ModelsKey.Add(mergedModel);
            }
        }

        public void PutExtrusion(IGraphicsHost graphicsHost, IPhysicsHost physicsHost, SplineExtrusion extrusion, float sOffset)
        {
            TransformedModel? model = extrusion.Build(graphicsHost, physicsHost, this, WorldPose.Pose, sOffset);
            if (model is null) return;

            if (model is CollidableTransformedModel collidable)
            {
                collidable.Collider.CreateDebugModel(graphicsHost);
                collidable.Collider.DebugModel.Color = DebugColors[DebugColorIndex++];
                if (DebugColorIndex == DebugColors.Count) DebugColorIndex = 0;
            }

            ModelsKey.Add(model);
        }
    }
}
