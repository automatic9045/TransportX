using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Rendering;
using TransportX.Traffic;

using TransportX.Extensions.Traffic;

namespace TransportX.Domains.RoadTraffic.Traffic
{
    public class CarFactory : IEntityFactory
    {
        private static readonly EntitySpec Spec = new()
        {
            Width = Car.Width,
            Height = Car.Height,
            Length = Car.Length,
        };


        private readonly ModelResourceSet Model;
        private readonly ModelResourceSet BlinkerLightLModel;
        private readonly ModelResourceSet BlinkerLightRModel;
        private readonly ModelResourceSet BrakeLightModel;
        private readonly CarSpec CarSpec;

        EntitySpec IEntityFactory.Spec => Spec;

        public CarFactory(in ModelResourceSet model,
            in ModelResourceSet blinkerLightLModel, in ModelResourceSet blinkerLightRModel, in ModelResourceSet brakeLightModel, CarSpec carSpec)
        {
            Model = model;
            BlinkerLightLModel = blinkerLightLModel;
            BlinkerLightRModel = blinkerLightRModel;
            BrakeLightModel = brakeLightModel;
            CarSpec = carSpec;
        }

        public ITrafficEntity? Create(in TrafficSpawnContext context, ILanePath path, EntityDirection heading, float s)
        {
            DriverPersonality personality = new()
            {
                Factor = Random.Shared.NextSingle(),
                TimeHeadway = 1.5f + Random.Shared.NextSingle() * 1.5f, // 1.5～3
                StartUpReactionTime = 0.5f + Random.Shared.NextSingle() * 1, // 0.5～1.5
                CreepSpeed = 1.5f + Random.Shared.NextSingle() * 1.5f, // 1.5～3
            };

            Car car = new(context.PhysicsHost, context.Registry, context.TrafficType, Model, BlinkerLightLModel, BlinkerLightRModel, BrakeLightModel, CarSpec, personality);
            context.Bodies.Add(car);
            if (!car.Spawn(path, heading, s))
            {
                context.Bodies.Remove(car);
                car.Dispose();
                return null;
            }

            car.Sensor.DebugName = $"{nameof(Car)}_Sensor";

            return car;
        }

        public void Destroy(in TrafficSpawnContext context, ITrafficEntity entity)
        {
            if (entity is not Car car) throw new ArgumentException($"このファクトリで生成された {nameof(Car)} ではありません。", nameof(entity));

            context.Bodies.Remove(car);
            car.Dispose();
        }
    }
}
