using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Direct3D;

using TransportX.Components;
using TransportX.Rendering;
using TransportX.Spatial;
using TransportX.Traffic;

namespace TransportX.Network
{
    public abstract class LanePath : ILanePath
    {
        protected const float SweepBack = 0.5f;
        private const float SampleInterval = 2;


        protected readonly LaneWidth FromWidth;

        protected Material? DebugSpineMaterial = null;
        protected Material? DebugWingMaterial = null;
        protected LanePathDebugModel? DebugModel = null;

        public string Name { get; }

        public NetworkElement Owner => From.Port.Owner;
        public LaneTrafficGroup AllowedTraffic { get; }
        public FlowDirections Directions => From.Definition.Directions.GetOpposition();

        public LanePin From { get; }
        public LanePin To { get; }

        public IComponentCollection<IComponent> Components { get; } = new ComponentCollection<IComponent>();

        private readonly List<ITrafficEntity> EntitiesKey = [];
        public IReadOnlyList<ITrafficEntity> Entities => EntitiesKey;

        public abstract float Length { get; }

        public Vector4 DebugColor { get; set; } = Vector4.One;
        public string? DebugName
        {
            get => field;
            set
            {
                field = value;
                DebugModel?.DebugName = value is null ? null : $"{value}_LanePath";
            }
        } = null;

        protected LanePath(string name, LanePin from, LanePin to, LaneTrafficGroup allowedTraffic)
        {
            if (from.Port.Owner != to.Port.Owner) throw new ArgumentException($"同一 {nameof(NetworkElement)} 内のピンを指定する必要があります。", nameof(to));
            if (!from.Definition.Directions.IsOppositeOf(to.Definition.Directions)) throw new ArgumentException("始点ピンと終点ピンに指定された交通の方向が不整合です。", nameof(to));
            for (int i = 0; i < allowedTraffic.Types.Count; i++)
            {
                if (!from.Definition.AllowedTraffic.Contains(allowedTraffic.Types[i]))
                {
                    throw new ArgumentException("始点ピンで許容されていない進路種別が含まれています。", nameof(allowedTraffic));
                }
            }

            Name = name;
            From = from;
            To = to;
            AllowedTraffic = allowedTraffic;

            FromWidth = LaneWidth.Opposition(From.Definition.Width);
        }

        protected LanePath(string name, LanePin from, LanePin to) : this(name, from, to, from.Definition.AllowedTraffic)
        {
        }

        public virtual void Dispose()
        {
            DebugModel?.Dispose();
        }

        public Pose GetPose(float s)
        {
            if (s < 0)
            {
                Pose start = GetLocalPoseCore(0);
                Vector3 forward = Pose.TransformNormal(Vector3.UnitZ, start);
                return Pose.CreateWorldLH(start.Position + forward * s, forward, start.Up);
            }
            if (Length < s)
            {
                Pose end = GetLocalPoseCore(Length);
                Vector3 forward = Pose.TransformNormal(Vector3.UnitZ, end);
                return Pose.CreateWorldLH(end.Position + forward * (s - Length), forward, end.Up);
            }

            return GetLocalPoseCore(s);
        }

        protected abstract Pose GetLocalPoseCore(float s);

        public WorldPose GetWorldPose(float s)
        {
            return GetPose(s) * Owner.WorldPose;
        }

        public abstract LaneWidth GetWidth(float s);

        public virtual float ProjectToS(in WorldPose pose)
        {
            if (Length < 1e-3f) return 0;

            int sampleCount = int.Max(1, (int)float.Ceiling(Length / SampleInterval));
            float step = Length / sampleCount;

            float minSampleDistanceSquared = float.MaxValue;
            int bestSampleIndex = 0;

            for (int i = 0; i <= sampleCount; i++)
            {
                float sampleS = float.Min(Length, i * step);
                WorldPose samplePose = GetWorldPose(sampleS);
                float distanceSquared = pose.GetOffset(samplePose).LengthSquared();

                if (distanceSquared < minSampleDistanceSquared)
                {
                    minSampleDistanceSquared = distanceSquared;
                    bestSampleIndex = i;
                }
            }

            float roughS = float.Min(Length, bestSampleIndex * step);
            float rangeMin = float.Max(0, roughS - step);
            float rangeMax = float.Min(Length, roughS + step);

            for (int i = 0; i < 4; i++)
            {
                float mid1 = rangeMin + (rangeMax - rangeMin) * 0.333f;
                float mid2 = rangeMin + (rangeMax - rangeMin) * 0.667f;

                float d1 = pose.GetOffset(GetWorldPose(mid1)).LengthSquared();
                float d2 = pose.GetOffset(GetWorldPose(mid2)).LengthSquared();

                if (d1 < d2)
                {
                    rangeMax = mid2;
                }
                else
                {
                    rangeMin = mid1;
                }
            }

            return (rangeMin + rangeMax) * 0.5f;
        }

        public virtual void Enter(ITrafficEntity entity)
        {
            EntitiesKey.Add(entity);
        }

        public virtual void Exit(ITrafficEntity entity)
        {
            EntitiesKey.Remove(entity);
        }

        public void Draw(in TransformedDrawContext context)
        {
            if (context.Layer != RenderLayer.Network) throw new InvalidOperationException();

            if (DebugModel is null)
            {
                int stepCount = int.Max(1, (int)float.Ceiling(Length));

                List<Vertex> spineVertices = [];
                List<int> spineIndices = [];

                List<Vertex> wingVertices = [];
                List<int> wingIndices = [];

                int? prevSpineIndex = null;

                for (int i = 0; i <= stepCount; i++)
                {
                    float s = (i == stepCount) ? Length : (float)i;

                    Pose pose = GetPose(s);

                    int currentSpineIndex = spineVertices.Count;
                    spineVertices.Add(new Vertex(pose.Position, Vector4.One));

                    if (prevSpineIndex.HasValue)
                    {
                        spineIndices.Add(prevSpineIndex.Value);
                        spineIndices.Add(currentSpineIndex);
                    }
                    prevSpineIndex = currentSpineIndex;

                    if (SweepBack <= s)
                    {
                        float sWing = s - SweepBack;
                        Pose wingPose = GetPose(sWing);
                        LaneWidth wingWidth = GetWidth(sWing);

                        Vector3 wingRight = Pose.TransformNormal(Vector3.UnitX, wingPose);

                        int leftIndex = wingVertices.Count;
                        wingVertices.Add(new Vertex(wingPose.Position - wingRight * wingWidth.Left, Vector4.One));

                        int rightIndex = wingVertices.Count;
                        wingVertices.Add(new Vertex(wingPose.Position + wingRight * wingWidth.Right, Vector4.One));

                        int tipIndex = wingVertices.Count;
                        wingVertices.Add(new Vertex(pose.Position, Vector4.One));

                        wingIndices.Add(leftIndex);
                        wingIndices.Add(tipIndex);

                        wingIndices.Add(rightIndex);
                        wingIndices.Add(tipIndex);
                    }
                }

                DebugSpineMaterial = Material.Default();
                Mesh spineMesh = Mesh.Create(context.DeviceContext.Device, "Spine", spineVertices.ToArray(), spineIndices.ToArray(), DebugSpineMaterial, PrimitiveTopology.LineList);

                Mesh? wingMesh = null;
                if (0 < wingIndices.Count)
                {
                    DebugWingMaterial = Material.Default();
                    wingMesh = Mesh.Create(context.DeviceContext.Device, "Wing", wingVertices.ToArray(), wingIndices.ToArray(), DebugWingMaterial, PrimitiveTopology.LineList);
                }

                DebugModel = new LanePathDebugModel(spineMesh, wingMesh);
            }

            Vector4 linearDebugColor = DebugColor.ToLinear();
            DebugSpineMaterial!.BaseColor = linearDebugColor;
            if (DebugWingMaterial is not null)
            {
                DebugWingMaterial.BaseColor = new Vector4(linearDebugColor.AsVector3(), DebugColor.W * 0.25f);
            }

            Matrix4x4 world = (Owner.WorldPose.Pose * context.ChunkOffset.Pose).ToMatrix4x4();
            context.DrawModel(DebugModel, world);
        }
    }
}
