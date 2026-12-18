using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Traffic;

namespace TransportX.Extensions.Traffic
{
    public class RandomTrafficSpawner : ITrafficSpawner
    {
        private readonly ConcurrentDictionary<IEntityFactory, List<ITrafficEntity>> Entities = [];

        private readonly TrafficSpawnContext Context;

        private readonly float Density;
        private readonly float AssumedSpeed;

        private IReadOnlyList<(ILanePath Path, EntityDirection Heading)> SourcePaths = [];
        private float[] CumulativeWeights = [];
        private float TotalWeight;
        private TimeSpan SinceLastSpawn = TimeSpan.Zero;

        public IList<IEntityFactory> EntityFactories { get; } = [];

        public RandomTrafficSpawner(in TrafficSpawnContext context, float density, float assumedSpeed)
        {
            Context = context;

            Density = density;
            AssumedSpeed = float.Max(1e-3f, assumedSpeed);
        }

        public void Initialize(IEnumerable<ILanePath> paths, IEnumerable<NetworkPort> sourcePorts)
        {
            if (Density <= 1e-6f) return;

            foreach (ILanePath path in paths)
            {
                if (path.Owner is NetworkNode) continue;
                if (!path.AllowedTraffic.Contains(Context.TrafficType)) continue;

                float density = Density;
                if (path.Components.TryGet<TrafficDensityComponent>(out TrafficDensityComponent? component))
                {
                    density *= component.Factor;
                }

                float s = 0;
                while (s < path.Length)
                {
                    float u = 1 - Random.Shared.NextSingle();
                    float gap = -float.Log(u) / density;
                    s += gap;

                    if (path.Length <= s) break;

                    EntityDirection heading = path.Directions switch
                    {
                        FlowDirections.In => EntityDirection.Backward,
                        FlowDirections.Out => EntityDirection.Forward,
                        FlowDirections.InOut => Random.Shared.GetItems([EntityDirection.Forward, EntityDirection.Backward], 1)[0],
                        _ => throw new NotSupportedException(),
                    };
                    TrySpawnAt(path, heading, s);
                }
            }


            IEnumerable<LanePin> sourcePins = sourcePorts
                .SelectMany(port => port.Pins)
                .Where(pin => pin.Definition.AllowedTraffic.Contains(Context.TrafficType));

            var rawSourcePaths = sourcePins.SelectMany(pin => Enumerable.Concat(
                pin.SourcePaths.Where(path =>
                    path.AllowedTraffic.Contains(Context.TrafficType)
                    && path.Directions.HasFlag(FlowDirections.Out)).Select(path => (Path: path, Heading: EntityDirection.Forward)),
                pin.DestPaths.Where(path =>
                    path.AllowedTraffic.Contains(Context.TrafficType)
                    && path.Directions.HasFlag(FlowDirections.In)).Select(path => (Path: path, Heading: EntityDirection.Backward))))
                .ToArray();

            float[] cumulativeWeights = new float[rawSourcePaths.Length];
            float totalWeight = 0;
            SourcePaths = rawSourcePaths.Select((item, i) =>
            {
                float weight = Density * AssumedSpeed;
                if (item.Path.Components.TryGet<TrafficDensityComponent>(out TrafficDensityComponent? component))
                {
                    weight *= component.Factor;
                }

                totalWeight += weight;
                cumulativeWeights[i] = totalWeight;

                return (item.Path, item.Heading);
            }).ToArray();
            CumulativeWeights = cumulativeWeights;
            TotalWeight = totalWeight;
        }

        public void Tick(TimeSpan elapsed)
        {
            if (TotalWeight < 1e-6f || SourcePaths.Count == 0) return;

            SinceLastSpawn += elapsed;

            float spawnInterval = 1 / TotalWeight;
            if (spawnInterval < SinceLastSpawn.TotalSeconds)
            {
                SinceLastSpawn -= TimeSpan.FromSeconds(spawnInterval);

                float r = Random.Shared.NextSingle() * TotalWeight;

                int index = Array.BinarySearch(CumulativeWeights, r);
                if (index < 0) index = ~index;
                if (SourcePaths.Count <= index) index = SourcePaths.Count - 1;

                (ILanePath path, EntityDirection heading) = SourcePaths[index];
                TrySpawnAt(path, heading, heading == EntityDirection.Backward ? path.Length : 0);
            }
        }

        private ITrafficEntity? TrySpawnAt(ILanePath path, EntityDirection heading, float s)
        {
            IEntityFactory factory = EntityFactories[Random.Shared.Next(EntityFactories.Count)];

            if (path.GetWidth(s).Total < factory.Spec.Width) return null;

            for (int i = 0; i < path.Entities.Count; i++)
            {
                if (float.Abs(path.Entities[i].S - s) < factory.Spec.Length) return null;
            }

            ITrafficEntity entity;
            List<ITrafficEntity> entities = Entities.GetOrAdd(factory, _ => []);

            ITrafficEntity? disabledEntity = null;
            for (int i = 0; i < entities.Count; i++)
            {
                if (!entities[i].IsEnabled)
                {
                    disabledEntity = entities[i];
                    break;
                }
            }

            if (entities.Count == 0 || disabledEntity is null)
            {
                entity = factory.Create(Context);
                entities.Add(entity);
            }
            else
            {
                entity = disabledEntity;
            }

            bool spawned = entity.Spawn(path, heading, s);
            return spawned ? entity : null;
        }
    }
}
