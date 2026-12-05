using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using BepuPhysics;
using BepuPhysics.Collidables;

using TransportX.Rendering;
using TransportX.Rendering.Backend;

namespace TransportX.Physics
{
    public interface ICollider : IDisposable
    {
        IShape Shape { get; }
        TypedIndex ShapeIndex { get; }
        ColliderMaterial Material { get; }
        Pose Offset { get; }
        Pose OffsetInverse { get; }

        IDebugModel? DebugModel { get; }

        BodyInertia ComputeInertia(float mass);
        [MemberNotNull(nameof(DebugModel))]
        void CreateDebugModel(IGraphicsHost graphicsHost);
    }
}
