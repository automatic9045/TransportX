using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;

namespace TransportX.Physics
{
    public struct NarrowPhaseCallbacks : INarrowPhaseCallbacks
    {
        private readonly CollidableProperty<ColliderGroupHandle> Groups;
        private readonly CollidableProperty<ColliderMaterial> Materials;
        private Simulation Simulation;

        public NarrowPhaseCallbacks(CollidableProperty<ColliderGroupHandle> groups, CollidableProperty<ColliderMaterial> materials)
        {
            Groups = groups;
            Materials = materials;
            Simulation = null!;
        }

        public NarrowPhaseCallbacks()
        {
            throw new NotSupportedException();
        }

        public void Initialize(Simulation simulation)
        {
            Simulation = simulation;
            Groups.Initialize(simulation);
            Materials.Initialize(simulation);
        }

        public void Dispose()
        {
            Groups.Dispose();
            Materials.Dispose();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        {
            if (a.Mobility != CollidableMobility.Static)
            {
                ColliderGroupHandle aGroup = Groups.Allocate(a);
                ColliderGroupHandle bGroup = Groups.Allocate(b);

                if (aGroup == ColliderGroupHandle.Skip) return false;
                if (bGroup == ColliderGroupHandle.Skip) return false;
                if (aGroup != ColliderGroupHandle.None && aGroup == bGroup) return false;
            }

            return a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB)
        {
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
            ColliderMaterial a = Materials.Allocate(pair.A);
            ColliderMaterial b = Materials.Allocate(pair.B);

            if (!a.IsInitialized) a = ColliderMaterial.Default;
            if (!b.IsInitialized) b = ColliderMaterial.Default;

            pairMaterial = new PairMaterialProperties()
            {
                FrictionCoefficient = a.FrictionCoefficient * b.FrictionCoefficient,
                MaximumRecoveryVelocity = float.Max(a.MaximumRecoveryVelocity, b.MaximumRecoveryVelocity),
            };
            pairMaterial.SpringSettings = pairMaterial.MaximumRecoveryVelocity == a.MaximumRecoveryVelocity ? a.SpringSettings : b.SpringSettings;

            if (pairMaterial.SpringSettings.Frequency < 1)
            {
                pairMaterial.SpringSettings.Frequency = 1;
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold)
        {
            if (manifold.Count == 0 || Simulation is null) return true;

            // 面接触
            if ((manifold.Contact0.FeatureId & MeshReduction.FaceCollisionFlag) != 0) return true;

            CollidableReference meshCollidable;
            int triangleIndex;
            if (pair.A.Mobility == CollidableMobility.Static)
            {
                meshCollidable = pair.A;
                triangleIndex = childIndexA;
            }
            else if (pair.B.Mobility == CollidableMobility.Static)
            {
                meshCollidable = pair.B;
                triangleIndex = childIndexB;
            }
            else
            {
                return true;
            }

            StaticReference staticRef = Simulation.Statics[meshCollidable.StaticHandle];
            TypedIndex shapeIndex = staticRef.Shape;
            if (shapeIndex.Type != Mesh.Id) return true;

            ref Mesh mesh = ref Simulation.Shapes.GetShape<Mesh>(shapeIndex.Index);
            if ((uint)triangleIndex >= (uint)mesh.Triangles.Length) return true;

            ref Triangle triangle = ref mesh.Triangles[triangleIndex];
            Vector3 ab = (triangle.B - triangle.A) * mesh.Scale;
            Vector3 ac = (triangle.C - triangle.A) * mesh.Scale;
            Vector3 localNormal = Vector3.Cross(ab, ac);
            float lengthSquared = localNormal.LengthSquared();
            if (lengthSquared < 1e-12f) return true;

            localNormal /= float.Sqrt(lengthSquared);
            Vector3 faceNormal = Vector3.Transform(localNormal, staticRef.Pose.Orientation);

            if (float.Abs(faceNormal.Y) < 0.7f) return true;
            if (0.995f < float.Abs(Vector3.Dot(manifold.Normal, faceNormal))) return true;

            manifold.Count = 0;
            return false;
        }
    }
}
