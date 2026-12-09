using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;
using TransportX.Rendering.Pipelines;

namespace TransportX.Rendering
{
    public class Mesh : IMesh
    {
        private readonly uint IndexCount;

        public string Name { get; }
        public GPUBuffer VertexBuffer { get; }
        public GPUBuffer IndexBuffer { get; }
        public SDL.GPUPrimitiveType PrimitiveType { get; }
        public BoundingBox BoundingBox { get; }
        public Material Material { get; }
        public string? DebugName { get; set; }

        public Mesh(string name, GPUBuffer vertexBuffer, GPUBuffer indexBuffer, uint indexCount, BoundingBox boundingBox, Material material,
            SDL.GPUPrimitiveType primitiveType = SDL.GPUPrimitiveType.TriangleList)
        {
            Name = DebugName = name;
            VertexBuffer = vertexBuffer;
            IndexBuffer = indexBuffer;
            IndexCount = indexCount;
            PrimitiveType = primitiveType;
            BoundingBox = boundingBox;
            Material = material;
        }

        public static Mesh Create(GPUDevice device, string name, Vertex[] vertices, int[] indices, Material material,
            SDL.GPUPrimitiveType primitiveType = SDL.GPUPrimitiveType.TriangleList)
        {
            Vector3 min = new(float.MaxValue);
            Vector3 max = new(float.MinValue);
            foreach (Vertex vertex in vertices)
            {
                min = Vector3.Min(min, vertex.Position);
                max = Vector3.Max(max, vertex.Position);
            }

            BoundingBox boundingBox = new(min, max);

            GPUBuffer vertexBuffer = GPUTransfer.CreateAndUploadBuffer<Vertex>(device, SDL.GPUBufferUsageFlags.Vertex, vertices);
            GPUBuffer indexBuffer = GPUTransfer.CreateAndUploadBuffer<int>(device, SDL.GPUBufferUsageFlags.Index, indices);

            return new Mesh(name, vertexBuffer, indexBuffer, (uint)indices.Length, boundingBox, material, primitiveType);
        }

        public void Dispose()
        {
            VertexBuffer.Dispose();
            IndexBuffer.Dispose();
        }

        public unsafe void Draw(in InstancedDrawContext context, Material renderMaterial)
        {
            Span<SDL.GPUBufferBinding> vertexBindings = [
                new SDL.GPUBufferBinding { Buffer = VertexBuffer.Handle, Offset = 0 },
                new SDL.GPUBufferBinding { Buffer = context.DrawContext.InstanceBuffer.Handle, Offset = 0 },
            ];
            SDL.BindGPUVertexBuffers(context.DrawContext.RenderPass.Handle, 0, vertexBindings, 2);

            SDL.GPUBufferBinding indexBinding = new() { Buffer = IndexBuffer.Handle, Offset = 0 };
            SDL.BindGPUIndexBuffer(context.DrawContext.RenderPass.Handle, indexBinding, SDL.GPUIndexElementSize.IndexElementSize32Bit);

            if (context.DrawContext.BindMaterial)
            {
                MaterialConstants materialConstants = new()
                {
                    BaseColor = renderMaterial.BaseColor,
                    Emissive = renderMaterial.Emissive * 0.001f,
                    Roughness = renderMaterial.Roughness,
                    Metallic = renderMaterial.Metallic,
                    BaseTextureMode = (uint)renderMaterial.BaseColorTexture.Mode,
                    NormalTextureMode = (uint)renderMaterial.NormalTexture.Mode,
                    ORMTextureMode = (uint)renderMaterial.ORMTexture.Mode,
                    EmissiveTextureMode = (uint)renderMaterial.EmissiveTexture.Mode,
                };
                SDL.PushGPUFragmentUniformData(
                    context.DrawContext.CommandBuffer.Handle,
                    MainShaderSlots.PixelConstants.Material,
                    (nint)(&materialConstants),
                    (uint)sizeof(MaterialConstants));

                if (context.DrawContext.MaterialSampler is not null && context.DrawContext.DummyTexture is not null)
                {
                    nint samplerHandle = context.DrawContext.MaterialSampler.Handle;
                    nint dummyHandle = context.DrawContext.DummyTexture.Handle;

                    Span<SDL.GPUTextureSamplerBinding> bindings = [
                        new SDL.GPUTextureSamplerBinding { Texture = renderMaterial.BaseColorTexture.Texture?.Handle ?? dummyHandle, Sampler = samplerHandle },
                        new SDL.GPUTextureSamplerBinding { Texture = renderMaterial.NormalTexture.Texture?.Handle ?? dummyHandle, Sampler = samplerHandle },
                        new SDL.GPUTextureSamplerBinding { Texture = renderMaterial.ORMTexture.Texture?.Handle ?? dummyHandle, Sampler = samplerHandle },
                        new SDL.GPUTextureSamplerBinding { Texture = renderMaterial.EmissiveTexture.Texture?.Handle ?? dummyHandle, Sampler = samplerHandle },
                    ];
                    SDL.BindGPUFragmentSamplers(context.DrawContext.RenderPass.Handle, MainShaderSlots.PixelTextures.BaseColor, bindings, 4);
                }

                context.DrawContext.LightBufferWorkaround?.BindPerDraw(context.DrawContext.RenderPass, MainShaderSlots.PixelStorageBuffers.Lights);
            }

            SDL.DrawGPUIndexedPrimitives(
                context.DrawContext.RenderPass.Handle,
                IndexCount,
                (uint)context.InstanceCount,
                0,
                0,
                (uint)context.InstanceOffset);
        }

        public void Draw(in InstancedDrawContext context)
        {
            Draw(context, Material);
        }
    }
}
