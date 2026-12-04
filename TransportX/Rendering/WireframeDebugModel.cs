using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;

namespace TransportX.Rendering
{
    public class WireframeDebugModel : IDebugModel
    {
        private static ID3D11Device? TargetDevice = null;
        private static int ReferenceCount = 0;

        protected static ID3D11DepthStencilState? DepthState = null;
        protected static ID3D11BlendState? AlphaBlendState = null;
        protected static ID3D11RasterizerState? RasterizerState = null;


        protected readonly IReadOnlyList<IMesh> Meshes;

        public BoundingBox BoundingBox { get; }

        public virtual string? DebugName
        {
            get => field;
            set
            {
                field = value;
                foreach (IMesh mesh in Meshes) mesh.DebugName = value;
            }
        } = null;

        public virtual Vector4 Color
        {
            get => field;
            set
            {
                field = value;
                Vector4 linearColor = field.ToLinear();
                foreach (IMesh mesh in Meshes) mesh.Material.BaseColor = linearColor;
            }
        } = Vector4.One;

        public WireframeDebugModel(IReadOnlyList<IMesh> meshes)
        {
            ReferenceCount++;
            Meshes = meshes;

            BoundingBox boundingBox = Meshes.Count == 0 ? default : Meshes[0].BoundingBox;
            for (int i = 1; i < Meshes.Count; i++)
            {
                boundingBox = BoundingBox.CreateMerged(boundingBox, Meshes[i].BoundingBox);
            }

            BoundingBox = boundingBox;
        }

        public static WireframeDebugModel CreateBoundingBox(ID3D11Device device, Material material, Vector3 min, Vector3 max)
        {
            Vector3[] points = [
                new(min.X, min.Y, min.Z),
                new(max.X, min.Y, min.Z),
                new(min.X, max.Y, min.Z),
                new(max.X, max.Y, min.Z),
                new(min.X, min.Y, max.Z),
                new(max.X, min.Y, max.Z),
                new(min.X, max.Y, max.Z),
                new(max.X, max.Y, max.Z),
            ];

            Vertex[] vertices = points.Select(p => new Vertex(p, Vector4.One)).ToArray();

            int[] indices = [
                0, 1, 1, 3, 3, 2, 2, 0,
                4, 5, 5, 7, 7, 6, 6, 4,
                0, 4, 1, 5, 2, 6, 3, 7,
            ];

            Mesh mesh = Mesh.Create(device, string.Empty, vertices, indices, material, PrimitiveTopology.LineList);
            return new WireframeDebugModel([mesh]);
        }

        public virtual void Dispose()
        {
            foreach (IMesh mesh in Meshes) mesh.Dispose();

            ReferenceCount--;
            if (ReferenceCount == 0)
            {
                TargetDevice = null;

                DepthState?.Dispose();
                AlphaBlendState?.Dispose();
                RasterizerState?.Dispose();

                DepthState = null;
                AlphaBlendState = null;
                RasterizerState = null;
            }
        }

        public virtual void Submit(IInstanceCollector collector, in Matrix4x4 world)
        {
            collector.Submit(this, world);
        }

        public virtual void Draw(in InstancedDrawContext context)
        {
            if (TargetDevice != context.DrawContext.DeviceContext.Device)
            {
                DepthState?.Dispose();
                AlphaBlendState?.Dispose();
                RasterizerState?.Dispose();

                TargetDevice = context.DrawContext.DeviceContext.Device;

                DepthStencilDescription dDesc = new()
                {
                    DepthEnable = true,
                    DepthWriteMask = DepthWriteMask.All,
                    DepthFunc = ComparisonFunction.LessEqual,
                    StencilEnable = false,
                };
                DepthState = context.DrawContext.DeviceContext.Device.CreateDepthStencilState(dDesc);

                BlendDescription bDesc = new();
                bDesc.RenderTarget[0] = new RenderTargetBlendDescription()
                {
                    BlendEnable = true,
                    SourceBlend = Blend.SourceAlpha,
                    DestinationBlend = Blend.InverseSourceAlpha,
                    BlendOperation = BlendOperation.Add,
                    SourceBlendAlpha = Blend.One,
                    DestinationBlendAlpha = Blend.Zero,
                    BlendOperationAlpha = BlendOperation.Add,
                    RenderTargetWriteMask = ColorWriteEnable.All,
                };
                AlphaBlendState = context.DrawContext.DeviceContext.Device.CreateBlendState(bDesc);

                RasterizerDescription rsDesc = new()
                {
                    CullMode = CullMode.None,
                    FillMode = FillMode.Wireframe,
                    DepthClipEnable = true,
                };
                RasterizerState = context.DrawContext.DeviceContext.Device.CreateRasterizerState(rsDesc);
            }

            context.DrawContext.DeviceContext.OMGetDepthStencilState(out ID3D11DepthStencilState? oldDState, out uint oldRef);
            ID3D11BlendState? oldBState = context.DrawContext.DeviceContext.OMGetBlendState(out Color4 oldBFactor, out uint oldBMask);
            ID3D11RasterizerState? oldRSState = context.DrawContext.DeviceContext.RSGetState();

            context.DrawContext.DeviceContext.OMSetDepthStencilState(DepthState);
            context.DrawContext.DeviceContext.OMSetBlendState(AlphaBlendState);
            context.DrawContext.DeviceContext.RSSetState(RasterizerState);

            foreach (IMesh mesh in Meshes) mesh.Draw(context);

            context.DrawContext.DeviceContext.OMSetDepthStencilState(oldDState, oldRef);
            context.DrawContext.DeviceContext.OMSetBlendState(oldBState, oldBFactor, oldBMask);
            context.DrawContext.DeviceContext.RSSetState(oldRSState);

            oldDState?.Dispose();
            oldBState?.Dispose();
            oldRSState?.Dispose();
        }
    }
}
