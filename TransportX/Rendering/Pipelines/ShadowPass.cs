using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using TransportX.Mathematics;

using TransportX.Bodies;
using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Spatial;
using TransportX.Worlds;

namespace TransportX.Rendering.Pipelines
{
    public class ShadowPass : IRenderPass
    {
        private const int CascadeCount = 3;
        private const float MinShadowTexels = 3;
        private static readonly IReadOnlyList<float> CascadeRadii = [20, 70, 250];

        private const uint ShadowVertexConstantSlot = 0;


        protected readonly RenderResourceSet Resources;
        protected readonly ShadowOptions Options;

        protected readonly GPUGraphicsPipeline Pipeline;
        protected readonly GPUSampler ComparisonSampler;

        protected readonly ShadowMap ShadowMap;
        protected readonly ShadowCamera ShadowCamera;

        protected readonly RenderQueue[] RenderQueues;
        protected readonly ShadowCascade[] Cascades = new ShadowCascade[CascadeCount];

        public unsafe ShadowPass(RenderResourceSet resources, ShadowOptions options)
        {
            Resources = resources;
            Options = options;

            RenderQueues = new RenderQueue[CascadeCount];
            for (int i = 0; i < CascadeCount; i++)
            {
                RenderQueues[i] = new RenderQueue();
            }

            GPUDevice device = Resources.Context.Device;

            using GPUShader vertexShader = ShaderFactory.CreateGraphicsShader(device, "ShadowVS.hlsl", "main", ShaderCross.ShaderStage.Vertex);
            using GPUShader fragmentShader = ShaderFactory.CreateGraphicsShaderFromSource(device, "void main() {}", "main", ShaderCross.ShaderStage.Fragment);

            ReadOnlySpan<SDL.GPUVertexBufferDescription> vertexBuffers = IRenderer.DefaultVertexBufferDescriptions;
            ReadOnlySpan<SDL.GPUVertexAttribute> vertexAttributes = IRenderer.DefaultVertexAttributes;

            fixed (SDL.GPUVertexBufferDescription* pVertexBuffers = vertexBuffers)
            fixed (SDL.GPUVertexAttribute* pVertexAttributes = vertexAttributes)
            {
                SDL.GPUGraphicsPipelineCreateInfo pipelineInfo = new()
                {
                    VertexShader = vertexShader.Handle,
                    FragmentShader = fragmentShader.Handle,
                    VertexInputState = new SDL.GPUVertexInputState()
                    {
                        VertexBufferDescriptions = (nint)pVertexBuffers,
                        NumVertexBuffers = (uint)vertexBuffers.Length,
                        VertexAttributes = (nint)pVertexAttributes,
                        NumVertexAttributes = (uint)vertexAttributes.Length,
                    },
                    PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                    RasterizerState = new SDL.GPURasterizerState()
                    {
                        FillMode = SDL.GPUFillMode.Fill,
                        CullMode = SDL.GPUCullMode.None,
                        FrontFace = SDL.GPUFrontFace.Clockwise,
                        DepthBiasConstantFactor = 0,
                        DepthBiasClamp = 0.01f,
                        DepthBiasSlopeFactor = 1.5f,
                        EnableDepthBias = true,
                        EnableDepthClip = true,
                    },
                    MultisampleState = new SDL.GPUMultisampleState()
                    {
                        SampleCount = SDL.GPUSampleCount.SampleCount1,
                    },
                    DepthStencilState = new SDL.GPUDepthStencilState()
                    {
                        CompareOp = SDL.GPUCompareOp.Less,
                        EnableDepthTest = true,
                        EnableDepthWrite = true,
                        EnableStencilTest = false,
                    },
                    TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo()
                    {
                        ColorTargetDescriptions = nint.Zero,
                        NumColorTargets = 0,
                        DepthStencilFormat = SDL.GPUTextureFormat.D32Float,
                        HasDepthStencilTarget = true,
                    },
                };

                nint pipelineHandle = SDL.CreateGPUGraphicsPipeline(device.Handle, pipelineInfo);
                if (pipelineHandle == nint.Zero)
                {
                    throw new InvalidOperationException($"シャドウパイプラインの作成に失敗しました: {SDL.GetError()}");
                }
                Pipeline = new GPUGraphicsPipeline(device, pipelineHandle);
            }

            ComparisonSampler = new GPUSampler(device, new SDL.GPUSamplerCreateInfo()
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
                CompareOp = SDL.GPUCompareOp.LessOrEqual,
                MinLod = 0,
                MaxLod = float.MaxValue,
                EnableCompare = true,
            });

            ShadowMap = new ShadowMap(device, Options.Resolution, CascadeCount);
            ShadowCamera = new ShadowCamera();
        }

        public void Dispose()
        {
            for (int i = 0; i < RenderQueues.Length; i++)
            {
                RenderQueues[i].Dispose();
            }
            Pipeline.Dispose();
            ComparisonSampler.Dispose();
            ShadowMap.Dispose();
        }

        public void Execute(in RenderPassContext context, WorldBase world)
        {
            if (0 < Options.Resolution)
            {
                UpdateCamera(world.DirectionalLight.Direction, context.ViewContext);
                Render(world.Chunks, world.Bodies);
            }
            Bind();
        }

        private void UpdateCamera(Vector3 lightDirection, in ViewContext viewContext)
        {
            ShadowCamera.LocateChunk(viewContext.WorldPose.Chunk);

            Matrix4x4.Invert(viewContext.View, out Matrix4x4 viewInverse);

            float tanHalfFovX = 1 / viewContext.Projection.M11;
            float tanHalfFovY = 1 / viewContext.Projection.M22;

            for (int i = 0; i < CascadeCount; i++)
            {
                float nearSplit = i == 0 ? 0.1f : CascadeRadii[i - 1];
                float farSplit = CascadeRadii[i];

                float sliceCenterZ = 0.5f * (nearSplit + farSplit);
                Vector3 sliceCenterView = new(0, 0, sliceCenterZ);

                Vector3 farCornerView = new(farSplit * tanHalfFovX, farSplit * tanHalfFovY, farSplit);
                float sphereRadiusSquared = Vector3.DistanceSquared(sliceCenterView, farCornerView);
                float sphereRadius = float.Sqrt(sphereRadiusSquared);

                Vector3 sphereCenterWorld = Vector3.Transform(sliceCenterView, viewInverse);

                float pullback = sphereRadius + (Options.DrawChunkCount + 1) * Chunk.Size;
                Vector3 upVector = 0.99f < float.Abs(lightDirection.Y) ? Vector3.UnitZ : Vector3.UnitY;
                Matrix4x4 shadowView = Matrix4x4.CreateLookAtLeftHanded(-lightDirection * pullback, Vector3.Zero, upVector);

                Vector3 centerInLightSpace = Vector3.Transform(sphereCenterWorld, shadowView);

                float minX = centerInLightSpace.X - sphereRadius;
                float maxX = centerInLightSpace.X + sphereRadius;
                float minY = centerInLightSpace.Y - sphereRadius;
                float maxY = centerInLightSpace.Y + sphereRadius;

                if (0 < Options.Resolution)
                {
                    float worldUnitsPerTexel = sphereRadius * 2 / Options.Resolution;
                    minX = float.Floor(minX / worldUnitsPerTexel) * worldUnitsPerTexel;
                    maxX = minX + sphereRadius * 2;
                    minY = float.Floor(minY / worldUnitsPerTexel) * worldUnitsPerTexel;
                    maxY = minY + sphereRadius * 2;
                }

                float minZ = 0;
                float maxZ = centerInLightSpace.Z + sphereRadius;

                Matrix4x4 lightProjection = Matrix4x4.CreateOrthographicOffCenterLeftHanded(minX, maxX, minY, maxY, minZ, maxZ);

                Cascades[i] = new ShadowCascade()
                {
                    LightView = shadowView,
                    LightProjection = lightProjection,
                    LightViewProjection = shadowView * lightProjection,
                    SplitDepth = farSplit,
                    Radius = sphereRadius,
                    ZRange = maxZ - minZ,
                };
            }
        }

        private unsafe void Render(ChunkCollection chunks, IReadOnlyList<RigidBody> bodies)
        {
            GPUDevice device = Resources.Context.Device;
            GPUCommandBuffer cmd = Resources.Context.CommandBuffer;
            int resolution = Options.Resolution;

            for (int i = 0; i < CascadeCount; i++)
            {
                ShadowCascade cascade = Cascades[i];
                ViewContext shadowViewContext = ShadowCamera.CreateViewContext(cascade.LightView, cascade.LightProjection);
                float minExtent = cascade.Radius * 2 / resolution * MinShadowTexels;
                ShadowCullingVolume culler = new(new BoundingFrustum(cascade.LightViewProjection), minExtent);

                RenderQueue queue = RenderQueues[i];
                queue.SubmitChunks(device, shadowViewContext, culler, chunks, RenderLayer.Normal, RenderPassPurpose.ShadowDepth, Options.DrawChunkCount);
                queue.SubmitBodies(device, shadowViewContext, culler, bodies, RenderLayer.Normal, RenderPassPurpose.ShadowDepth, Options.DrawChunkCount);
                queue.Upload(device, cmd, Resources.InstanceBuffer);
            }

            SDL.GPUDepthStencilTargetInfo depthTarget = new()
            {
                Texture = ShadowMap.Texture.Handle,
                ClearDepth = 1.0f,
                LoadOp = SDL.GPULoadOp.Clear,
                StoreOp = SDL.GPUStoreOp.Store,
                StencilLoadOp = SDL.GPULoadOp.DontCare,
                StencilStoreOp = SDL.GPUStoreOp.DontCare,
            };
            GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [], 0, depthTarget));
            SDL.BindGPUGraphicsPipeline(renderPass.Handle, Pipeline.Handle);

            DrawContext drawContext = new()
            {
                CommandBuffer = cmd,
                RenderPass = renderPass,
                InstanceBuffer = Resources.InstanceBuffer.Buffer,
                BindMaterial = false,
            };

            for (int i = 0; i < CascadeCount; i++)
            {
                int offsetX = i * resolution;
                SDL.SetGPUViewport(renderPass.Handle, new SDL.GPUViewport()
                {
                    X = offsetX,
                    Y = 0,
                    W = resolution,
                    H = resolution,
                    MinDepth = 0,
                    MaxDepth = 1,
                });
                SDL.SetGPUScissor(renderPass.Handle, new SDL.Rect()
                {
                    X = offsetX,
                    Y = 0,
                    W = resolution,
                    H = resolution,
                });

                ShadowConstants shadowConstants = new()
                {
                    LightViewProjection = Matrix4x4.Transpose(Cascades[i].LightViewProjection),
                };
                SDL.PushGPUVertexUniformData(cmd.Handle, ShadowVertexConstantSlot, (nint)(&shadowConstants), (uint)sizeof(ShadowConstants));

                RenderQueues[i].Render(drawContext);
            }

            SDL.EndGPURenderPass(renderPass.Handle);

            for (int i = 0; i < CascadeCount; i++)
            {
                RenderQueues[i].Clear();
            }
        }

        private void Bind()
        {
            CSMSamplingConstants csmConstants;
            if (Options.Resolution <= 0)
            {
                csmConstants = new()
                {
                    LightViewProjection0 = Matrix4x4.Identity,
                    LightViewProjection1 = Matrix4x4.Identity,
                    LightViewProjection2 = Matrix4x4.Identity,
                    LightViewProjection3 = Matrix4x4.Identity,
                    SplitDepths = new Vector4(CascadeRadii[0], CascadeRadii[1], CascadeRadii[2], 0),
                    CascadeRadii = new Vector4(CascadeRadii[0], CascadeRadii[1], CascadeRadii[2], 1),
                    CascadeZRanges = Vector4.One,
                    Resolution = 1,
                };
            }
            else
            {
                csmConstants = new()
                {
                    LightViewProjection0 = Matrix4x4.Transpose(Cascades[0].LightViewProjection),
                    LightViewProjection1 = Matrix4x4.Transpose(Cascades[1].LightViewProjection),
                    LightViewProjection2 = Matrix4x4.Transpose(Cascades[2].LightViewProjection),
                    LightViewProjection3 = Matrix4x4.Identity,
                    SplitDepths = new Vector4(Cascades[0].SplitDepth, Cascades[1].SplitDepth, Cascades[2].SplitDepth, 0),
                    CascadeRadii = new Vector4(Cascades[0].Radius, Cascades[1].Radius, Cascades[2].Radius, 1),
                    CascadeZRanges = new Vector4(Cascades[0].ZRange, Cascades[1].ZRange, Cascades[2].ZRange, 1),
                    Resolution = Options.Resolution,
                };
            }

            Resources.Context.Shadow = new RenderContext.ShadowBindings()
            {
                Constants = csmConstants,
                MapTexture = ShadowMap.Texture,
                ComparisonSampler = ComparisonSampler,
            };
        }


        private readonly struct ShadowCullingVolume : ICullingVolume
        {
            private readonly BoundingFrustum Frustum;
            private readonly float MinExtentSquared;

            public ShadowCullingVolume(BoundingFrustum frustum, float minExtent)
            {
                Frustum = frustum;
                MinExtentSquared = minExtent * minExtent;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public ContainmentType Contains(in BoundingBox box)
            {
                if (Vector3.DistanceSquared(box.Min, box.Max) < MinExtentSquared) return ContainmentType.Disjoint;
                return Frustum.Contains(box);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Intersects(in BoundingBox box)
            {
                if (Vector3.DistanceSquared(box.Min, box.Max) < MinExtentSquared) return false;
                return Frustum.Intersects(box);
            }
        }
    }
}
