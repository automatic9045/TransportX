using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class BackgroundModelsPass : ScenePassBase
    {
        public BackgroundModelsPass(RenderResourceSet resources) : base(resources)
        {
        }

        public override void Execute(in ViewPassContext context, WorldBase world)
        {
            if (context.Surface.Size.Width == 0 || context.Surface.Size.Height == 0) return;

            Matrix4x4 viewProjection = context.ViewContext.View * context.ViewContext.Projection;
            bool hasIBL = Resources.Context.IBL.EnvironmentTexture is not null;

            SceneConstants sceneConstants = new()
            {
                ViewProjection = Matrix4x4.Transpose(viewProjection),
                CameraPosition = context.ViewContext.WorldPose.Pose.Position,
                LightCount = 0,
                LightColor = world.DirectionalLight.Color.Linear,
                IBLIntensity = hasIBL ? world.DefaultEnvironment.IBL.Intensity : 0,
                LightDirection = world.DirectionalLight.Direction,
                LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                PassFlags = (uint)(context.Flags | RenderPassFlags.DisableShadows | RenderPassFlags.InfiniteDepth),
                OutputMode = (uint)context.OutputMode,
                ViewportSizeInverse = new Vector2(1f / context.Surface.Size.Width, 1f / context.Surface.Size.Height),
                IBLSaturation = world.DefaultEnvironment.IBL.Saturation,
            };

            RenderQueue.SubmitBackground(Resources.Context.Device, context.ViewContext, world.BackgroundModels, context.Purpose);
            ExecuteDrawPass(context, sceneConstants);
        }
    }
}
