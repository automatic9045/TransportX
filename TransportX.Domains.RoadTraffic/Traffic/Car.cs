using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Physics;
using TransportX.Rendering;
using TransportX.Spatial;
using TransportX.Traffic;

using TransportX.Extensions.Traffic;

using TransportX.Domains.RoadTraffic.Network;
using TransportX.Domains.RoadTraffic.Traffic.Sensors;

namespace TransportX.Domains.RoadTraffic.Traffic
{
    public class Car : AgentBase
    {
        private const float FrontWheelOffset = -0.7f;
        private const float RearWheelOffset = -3.2f;

        internal new const float Width = 1.8f;
        internal new const float Height = 1.5f;
        internal new const float Length = 3.6f;


        private readonly CarSpec Spec;

        private readonly float BlinkerDistance;

        private readonly BlinkerLight LeftBlinkerLight;
        private readonly BlinkerLight RightBlinkerLight;
        private readonly BrakeLight BrakeLight;
        private readonly SpatialTrafficSensor SpatialSensor;

        public override IRouteNavigator Navigator { get; }
        public override ILaneTracker LaneTracker { get; }
        public override IPoseSolver PoseSolver { get; }
        public override ITrafficSensor Sensor { get; }
        public override IDriver Driver { get; }

        public Car(IPhysicsHost physicsHost, ITrafficRegistry registry, LaneTrafficType trafficType,
            in ModelResourceSet model, in ModelResourceSet blinkerLightLModel, in ModelResourceSet blinkerLightRModel, in ModelResourceSet brakeLightModel,
            CarSpec spec, DriverPersonality personality) : base(physicsHost)
        {
            Spec = spec;

            Navigator = new RandomRouteNavigator(trafficType);
            LaneTracker = new LaneTracker(Navigator, Width, Height, Length);
            PoseSolver = new TwoPointPoseSolver(FrontWheelOffset, RearWheelOffset);


            NetworkTrafficSensor networkSensor = new(LaneTracker, PoseSolver)
            {
                DebugColor = ColorRgba.FromSrgb(0, 1, 1),
            };
            SpatialSensor = new SpatialTrafficSensor(LaneTracker, PoseSolver, registry, obstacle => obstacle == networkSensor.Target || obstacle == this)
            {
                DebugColor = ColorRgba.FromSrgb(1, 0, 1),
            };
            SignalSensor signalSensor = new(LaneTracker, PoseSolver)
            {
                DebugColor = ColorRgba.FromSrgb(1, 1, 0),
            };
            PriorityTrafficSensor prioritySensor = new(LaneTracker, PoseSolver)
            {
                DebugColor = ColorRgba.FromSrgb(1, 1, 0),
            };
            Sensor = new CompositeTrafficSensor([networkSensor, SpatialSensor, signalSensor, prioritySensor]);

            Driver = new CarDriver(LaneTracker, Sensor, Spec, personality);
            BlinkerDistance = 40 - personality.Factor * 20; // 20～40

            Structure.AttachKinematicOrNonCollision(model, Pose.Identity);
            TransformedModel blinkerLightL = Structure.Attach(blinkerLightLModel, Pose.Identity);
            TransformedModel blinkerLightR = Structure.Attach(blinkerLightRModel, Pose.Identity);
            TransformedModel brakeLight = Structure.Attach(brakeLightModel, Pose.Identity);

            TimeSpan blinkerPeriod = TimeSpan.FromSeconds(0.8f);
            LeftBlinkerLight = new BlinkerLight(blinkerLightL, blinkerPeriod);
            RightBlinkerLight = new BlinkerLight(blinkerLightR, blinkerPeriod);
            BrakeLight = new BrakeLight(brakeLight);
        }

        public override void Tick(TimeSpan elapsed)
        {
            SpatialSensor.IsEnabled = int.Abs(FromCamera.X) < SimulationChunkCount && int.Abs(FromCamera.Z) < SimulationChunkCount;

            base.Tick(elapsed);
            if (!IsEnabled) return;

            float deflection = 0;
            if (Path!.Components.TryGet<PathDeflectionComponent>(out PathDeflectionComponent? component))
            {
                deflection = component.GetDeflection(Heading);
            }
            else
            {
                float distance = Path.Length - new LanePathView(Path, Heading).ToViewS(S);
                for (int i = 0; i < Navigator.PlannedRoute.Count; i++)
                {
                    if (BlinkerDistance < distance) break;

                    LanePathView planned = Navigator.PlannedRoute[i];
                    if (planned.Source.Components.TryGet<PathDeflectionComponent>(out component))
                    {
                        deflection = component.GetDeflection(planned.Reverse);
                        break;
                    }

                    distance += planned.Source.Length;
                }
            }

            LeftBlinkerLight.IsActive = deflection <= -0.5f;
            RightBlinkerLight.IsActive = 0.5f <= deflection;
            BrakeLight.IsActive = SVelocity == 0 || Driver.Acceleration * (int)Heading < -Spec.BrakeLightDecelerationThreshold;

            LeftBlinkerLight.Tick(elapsed);
            RightBlinkerLight.Tick(elapsed);
            BrakeLight.Tick(elapsed);
        }

        public override void Draw<TCuller>(in TransformedDrawContext context, in TCuller culler)
        {
            base.Draw(context, culler);
            if (IsEnabled && context.Layer == RenderLayer.Traffic) Sensor.Draw(context);
        }
    }
}
