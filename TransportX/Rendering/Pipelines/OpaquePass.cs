using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class OpaquePass : ScenePassBase
    {
        protected readonly LightQueue LightQueue = new();

        public OpaquePass(RenderResourceSet resources) : base(resources)
        {
        }

        public override void Execute(in ViewPassContext context, WorldBase world)
        {
            if (context.Surface.Size.Width == 0 || context.Surface.Size.Height == 0) return;

            bool reflect = context.Flags.HasFlag(RenderPassFlags.Reflect);
            bool hasIBL = Resources.Context.IBL.EnvironmentTexture is not null;

            Matrix4x4 viewProjection = context.ViewContext.View * context.ViewContext.Projection;

            Matrix4x4 cullingViewProjection = viewProjection;
            if (reflect) cullingViewProjection *= Matrix4x4.CreateScale(-1, 1, 1);
            FrustumCullingVolume culler = new(new BoundingFrustum(cullingViewProjection));

            LightQueue.SubmitLights(context.ViewContext, culler, world.Chunks, world.Bodies, context.Options.DrawChunkCount);
            int lightCount = LightQueue.Upload(Resources.Context.Device, Resources.Context.CommandBuffer, Resources.LightBuffer);
            LightQueue.Clear();

            SceneConstants sceneConstants = new()
            {
                ViewProjection = Matrix4x4.Transpose(viewProjection),
                CameraPosition = context.ViewContext.WorldPose.Pose.Position,
                LightCount = (uint)lightCount,
                LightColor = world.DirectionalLight.Color.Linear,
                IBLIntensity = hasIBL ? world.DefaultEnvironment.IBL.Intensity : 0,
                LightDirection = world.DirectionalLight.Direction,
                LightIntensity = world.DirectionalLight.Intensity * 0.001f,
                PassFlags = (uint)context.Flags,
                OutputMode = (uint)context.OutputMode,
                ViewportSizeInverse = new Vector2(1f / context.Surface.Size.Width, 1f / context.Surface.Size.Height),
                IBLSaturation = world.DefaultEnvironment.IBL.Saturation,
            };

            RenderQueue.SubmitChunks(Resources.Context.Device, context.ViewContext, culler, world.Chunks, RenderLayer.Normal, context.Purpose, context.Options.DrawChunkCount);
            RenderQueue.SubmitBodies(Resources.Context.Device, context.ViewContext, culler, world.Bodies, RenderLayer.Normal, context.Purpose, context.Options.DrawChunkCount);
            ExecuteDrawPass(context, sceneConstants);
        }
    }
}
