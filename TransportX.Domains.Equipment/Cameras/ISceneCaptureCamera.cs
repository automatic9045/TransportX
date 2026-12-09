using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Collections;
using TransportX.Rendering;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;

namespace TransportX.Domains.Equipment.Cameras
{
    public interface ISceneCaptureCamera : IDisposable
    {
        public static readonly RenderPassPurpose Purpose = new("SceneCapture");


        IWorldObject AttachedTo { get; }

        RenderTarget RenderTarget { get; }
        RenderTarget DepthTarget { get; }
        RenderSurface Surface => new()
        {
            ColorTexture = RenderTarget.Texture,
            DepthTexture = DepthTarget.Texture,
            Size = RenderTarget.Size,
            ColorFormat = RenderTarget.Format,
            DepthFormat = DepthTarget.Format,
        };

        DrainableMax<float> MaxScreenRatio { get; }
        RenderPassFlags RenderFlags { get; }

        ViewContext CreateViewContext(in ViewContext baseViewContext);
    }
}
