using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Bodies;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;

using TransportX.Mathematics;

namespace TransportX.Rendering.Pipelines
{
    public static class SceneSubmitter
    {
        public static void SubmitBackground(this IRenderQueue renderQueue,
            GPUDevice device, in ViewContext viewContext, IEnumerable<TransformedModel> models, RenderPassPurpose purpose)
        {
            TransformedDrawContext drawContext = new()
            {
                Device = device,
                RenderQueue = renderQueue,
                ChunkOffset = ChunkIndex.Zero,
                ViewContext = viewContext,
                Layer = RenderLayer.Normal,
                Purpose = purpose,
            };

            foreach (TransformedModel model in models)
            {
                model.Pose = new Pose(viewContext.WorldPose.Pose.Position);
                model.Draw(drawContext);
            }
        }

        public static void SubmitChunks<TCuller>(this IRenderQueue renderQueue, GPUDevice device, in ViewContext viewContext, in TCuller culler,
            ChunkCollection chunks, RenderLayer layer, RenderPassPurpose purpose, int drawChunkCount)
            where TCuller : struct, ICullingVolume
        {
            for (int i = drawChunkCount - 1; 0 <= i; i--)
            {
                for (int x = viewContext.WorldPose.Chunk.X - i; x <= viewContext.WorldPose.Chunk.X + i; x++)
                {
                    int dz = int.Abs(x - viewContext.WorldPose.Chunk.X) == i ? 1 : i * 2;
                    for (int z = viewContext.WorldPose.Chunk.Z - i; z <= viewContext.WorldPose.Chunk.Z + i; z += dz)
                    {
                        ChunkIndex chunkIndex = new(x, z);
                        if (chunks.TryGetValue(chunkIndex, out Chunk? chunk))
                        {
                            TransformedDrawContext drawContext = new()
                            {
                                Device = device,
                                RenderQueue = renderQueue,
                                ChunkOffset = chunkIndex - viewContext.WorldPose.Chunk,
                                ViewContext = viewContext,
                                Layer = layer,
                                Purpose = purpose,
                            };
                            chunk.Draw(drawContext, culler);
                        }
                    }
                }
            }
        }

        public static void SubmitBodies<TCuller>(this IRenderQueue renderQueue, GPUDevice device, in ViewContext viewContext, in TCuller culler,
            IReadOnlyList<RigidBody> bodies, RenderLayer layer, RenderPassPurpose purpose, int drawChunkCount)
            where TCuller : struct, ICullingVolume
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                RigidBody body = bodies[i];
                ChunkIndex chunkOffset = body.WorldPose.Chunk - viewContext.WorldPose.Chunk;
                if (drawChunkCount <= int.Abs(chunkOffset.X) || drawChunkCount <= int.Abs(chunkOffset.Z)) continue;

                TransformedDrawContext drawContext = new()
                {
                    Device = device,
                    RenderQueue = renderQueue,
                    ChunkOffset = chunkOffset,
                    ViewContext = viewContext,
                    Layer = layer,
                    Purpose = purpose,
                };
                body.Draw(drawContext, culler);
            }
        }

        public static void SubmitLights<TCuller>(this LightQueue lightQueue, in ViewContext viewContext, in TCuller culler,
            ChunkCollection chunks, IReadOnlyList<RigidBody> bodies, int drawChunkCount)
            where TCuller : struct, ICullingVolume
        {
            ChunkIndex cameraChunk = viewContext.WorldPose.Chunk;
            Vector3 cameraPos = viewContext.WorldPose.Pose.Position;

            for (int dx = -drawChunkCount; dx <= drawChunkCount; dx++)
            {
                for (int dz = -drawChunkCount; dz <= drawChunkCount; dz++)
                {
                    ChunkIndex index = new(cameraChunk.X + dx, cameraChunk.Z + dz);
                    if (!chunks.TryGetValue(index, out Chunk? chunk) || chunk.Lights.Count == 0) continue;

                    Vector3 chunkOffset = (chunk.Index - cameraChunk).Position;
                    foreach (Light light in chunk.Lights)
                    {
                        Quaternion orientation = light is SpotLight spot ? spot.Pose.Orientation : Quaternion.Identity;
                        TrySubmitLight(lightQueue, light, light.Position + chunkOffset, orientation, cameraPos, culler);
                    }
                }
            }

            for (int i = 0; i < bodies.Count; i++)
            {
                RigidBody body = bodies[i];
                if (body.Lights.Count == 0) continue;

                Vector3 chunkOffset = (body.WorldPose.Chunk - cameraChunk).Position;
                Pose bodyPose = body.WorldPose.Pose;
                foreach (Light light in body.Lights)
                {
                    Vector3 position = bodyPose.Position + Vector3.Transform(light.Position, bodyPose.Orientation) + chunkOffset;
                    Quaternion orientation = light is SpotLight spot ? bodyPose.Orientation * spot.Pose.Orientation : Quaternion.Identity;
                    TrySubmitLight(lightQueue, light, position, orientation, cameraPos, culler);
                }
            }
        }

        private static void TrySubmitLight<TCuller>(LightQueue lightQueue, Light light, Vector3 position, Quaternion orientation, Vector3 cameraPos, in TCuller culler)
            where TCuller : struct, ICullingVolume
        {
            if (!light.IsEnabled || light.Intensity <= 0 || light.Range <= 0) return;

            Vector3 extent = new(light.Range);
            if (!culler.Intersects(new BoundingBox(position - extent, position + extent))) return;

            LightData data = new()
            {
                Position = position,
                Range = light.Range,
                Color = light.Color.Linear * (light.Intensity * 0.001f),
                Type = LightData.TypePoint,
            };

            if (light is SpotLight spot)
            {
                float innerAngle = spot.InnerConeAngle;
                float outerAngle = float.Max(innerAngle, spot.OuterConeAngle);
                data.Type = LightData.TypeSpot;
                data.Direction = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, orientation));
                data.InnerConeCos = float.Cos(innerAngle);
                data.OuterConeCos = float.Cos(outerAngle);
            }

            float distanceSq = Vector3.DistanceSquared(cameraPos, position);
            lightQueue.Submit(data, distanceSq);
        }
    }
}
