using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Pipelines;
using TransportX.Spatial;
using TransportX.Collections;

namespace TransportX.Domains.Equipment.Cameras
{
    public class SceneCaptureCamera : ISceneCaptureCamera
    {
        public IWorldObject AttachedTo { get; }

        public RenderTarget RenderTarget { get; }
        public RenderTarget DepthTarget { get; }

        public DrainableMax<float> MaxScreenRatio { get; } = new();

        public float FieldOfView { get; set; } = float.Pi / 4;
        public float AspectRatio { get; set; } = 1;
        public RenderPassFlags RenderFlags { get; set; } = RenderPassFlags.None;

        public event Action<SceneCaptureCamera>? Disposing;

        public SceneCaptureCamera(IWorldObject attachedTo, RenderTarget renderTarget, RenderTarget depthTarget)
        {
            AttachedTo = attachedTo;
            RenderTarget = renderTarget;
            DepthTarget = depthTarget;
        }

        public SceneCaptureCamera(IGraphicsHost graphicsHost, IWorldObject attachedTo, SizeI textureSize)
        {
            AttachedTo = attachedTo;

            SDL.GPUTextureCreateInfo renderDesc = new()
            {
                Type = SDL.GPUTextureType.TextureType2D,
                Format = SDL.GPUTextureFormat.R11G11B10UFloat,
                Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
                Width = (uint)textureSize.Width,
                Height = (uint)textureSize.Height,
                LayerCountOrDepth = 1,
                NumLevels = 1,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            };
            RenderTarget = new(graphicsHost.Device, renderDesc);

            SDL.GPUTextureFormat depthFormat = SDL.GPUTextureSupportsFormat(
                graphicsHost.Device.Handle,
                SDL.GPUTextureFormat.D32FloatS8Uint,
                SDL.GPUTextureType.TextureType2D,
                SDL.GPUTextureUsageFlags.DepthStencilTarget)
                    ? SDL.GPUTextureFormat.D32FloatS8Uint
                    : SDL.GPUTextureFormat.D24UnormS8Uint;

            SDL.GPUTextureCreateInfo depthDesc = new()
            {
                Type = SDL.GPUTextureType.TextureType2D,
                Format = depthFormat,
                Usage = SDL.GPUTextureUsageFlags.DepthStencilTarget,
                Width = (uint)textureSize.Width,
                Height = (uint)textureSize.Height,
                LayerCountOrDepth = 1,
                NumLevels = 1,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            };
            DepthTarget = new(graphicsHost.Device, depthDesc);
        }

        public void Dispose()
        {
            Disposing?.Invoke(this);

            RenderTarget.Dispose();
            DepthTarget.Dispose();
        }

        public ViewContext CreateViewContext(in ViewContext cameraViewContext)
        {
            WorldPose pose = AttachedTo.WorldPose;
            Vector3 positionInMonitorChunk = pose.Pose.Position;

            Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(FieldOfView, AspectRatio, 0.1f, 100);
            Vector3 cameraDirection;

            if (RenderFlags.HasFlag(RenderPassFlags.Reflect))
            {
                Vector3 positionInCameraChunk = cameraViewContext.WorldPose.Pose.Position + cameraViewContext.WorldPose.GetOffset(pose);
                Vector3 cameraPosition = cameraViewContext.WorldPose.Pose.Position;

                Vector3 viewDirection = cameraPosition == positionInCameraChunk ? pose.Pose.Direction : Vector3.Normalize(positionInCameraChunk - cameraPosition);
                cameraDirection = Vector3.Reflect(viewDirection, pose.Pose.Direction);

                projection.M11 = -projection.M11;
            }
            else
            {
                cameraDirection = pose.Pose.Direction;
            }

            Matrix4x4 view = Matrix4x4.CreateLookAtLeftHanded(positionInMonitorChunk, positionInMonitorChunk + cameraDirection, pose.Pose.Up);
            Pose monitorCameraPose = Pose.CreateWorldLH(positionInMonitorChunk, cameraDirection, pose.Pose.Up);
            WorldPose monitorCameraWorldPose = new(pose.Chunk, monitorCameraPose);

            return cameraViewContext with
            {
                View = view,
                WorldPose = monitorCameraWorldPose,
                Projection = projection,
            };
        }
    }
}
