using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using BepuPhysics;
using BepuPhysics.Collidables;
using Vortice.Direct3D;

using TransportX.Rendering;
using TransportX.Rendering.Backend;

namespace TransportX.Physics.Colliders
{
    public class BoxCollider : ColliderBase<Box>
    {
        public BoxCollider(Simulation simulation, Box shape, ColliderMaterial material, Pose offset)
            : base(simulation, shape, material, offset)
        {
        }

        public override BodyInertia ComputeInertia(float mass)
        {
            return Shape.ComputeInertia(mass);
        }

        protected override IDebugModel CreateDebugModelCore(IGraphicsHost graphicsHost)
        {
            Vertex[] vertices = [
                new(new Vector3(-Shape.HalfWidth, -Shape.HalfHeight, -Shape.HalfLength), Vector4.One),
                new(new Vector3( Shape.HalfWidth, -Shape.HalfHeight, -Shape.HalfLength), Vector4.One),
                new(new Vector3(-Shape.HalfWidth,  Shape.HalfHeight, -Shape.HalfLength), Vector4.One),
                new(new Vector3( Shape.HalfWidth,  Shape.HalfHeight, -Shape.HalfLength), Vector4.One),
                new(new Vector3(-Shape.HalfWidth, -Shape.HalfHeight,  Shape.HalfLength), Vector4.One),
                new(new Vector3( Shape.HalfWidth, -Shape.HalfHeight,  Shape.HalfLength), Vector4.One),
                new(new Vector3(-Shape.HalfWidth,  Shape.HalfHeight,  Shape.HalfLength), Vector4.One),
                new(new Vector3( Shape.HalfWidth,  Shape.HalfHeight,  Shape.HalfLength), Vector4.One),
            ];

            int[] indices = [
                0, 1, 1, 3, 3, 2, 2, 0,
                4, 5, 5, 7, 7, 6, 6, 4,
                0, 4, 1, 5, 2, 6, 3, 7,
            ];

            Material material = Rendering.Material.Default();
            Rendering.Mesh mesh = Rendering.Mesh.Create(graphicsHost.Device, string.Empty, vertices, indices, material, PrimitiveTopology.LineList);
            return new WireframeDebugModel([mesh]);
        }
    }
}
