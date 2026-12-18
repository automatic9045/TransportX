using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Network;
using TransportX.Traffic;
using TransportX.Rendering;

namespace TransportX.Extensions.Traffic
{
    public class CompositeTrafficSensor : ITrafficSensor
    {
        private readonly EmptySensor EmptySensorInstance = new();
        protected readonly IReadOnlyList<ITrafficSensor> Sensors;

        protected ITrafficSensor CurrentSensor;

        public bool IsEnabled { get; set; } = true;
        public float MaxDistance { get; set; } = float.MaxValue;

        public ITrafficEntity? Target => CurrentSensor.Target;
        public bool IsTargetOncoming => CurrentSensor.IsTargetOncoming;
        public float DistanceToTarget => CurrentSensor.DistanceToTarget;
        public float StopMargin => CurrentSensor.StopMargin;

        ColorRgba IDebugDrawable.DebugColor
        {
            get => CurrentSensor.DebugColor;
            set => CurrentSensor.DebugColor = value;
        }

        public string? DebugName
        {
            get => field;
            set
            {
                field = value;
                if (value is null)
                {
                    for (int i = 0; i < Sensors.Count; i++) Sensors[i].DebugName = null;
                }
                else
                {
                    for (int i = 0; i < Sensors.Count; i++) Sensors[i].DebugName = $"{value}_{i}";
                }
            }
        }

        public CompositeTrafficSensor(IReadOnlyList<ITrafficSensor> sensors)
        {
            Sensors = sensors;
            CurrentSensor = EmptySensorInstance;
        }

        public void Dispose()
        {
            for (int i = 0; i < Sensors.Count; i++) Sensors[i].Dispose();
        }

        public void Tick(IReadOnlyList<LanePathView> plannedRoute, TimeSpan elapsed)
        {
            if (!IsEnabled)
            {
                CurrentSensor = EmptySensorInstance;
                return;
            }

            ITrafficSensor currentSensor = EmptySensorInstance;
            for (int i = 0; i < Sensors.Count; i++)
            {
                ITrafficSensor sensor = Sensors[i];
                if (!sensor.IsEnabled) continue;

                float searchDistance = currentSensor == EmptySensorInstance ? MaxDistance : currentSensor.DistanceToTarget + currentSensor.StopMargin;
                sensor.MaxDistance = searchDistance;
                sensor.Tick(plannedRoute, elapsed);
                if (currentSensor == EmptySensorInstance || sensor.DistanceToTarget + sensor.StopMargin < searchDistance) currentSensor = sensor;
            }

            CurrentSensor = currentSensor;
        }

        public void Draw(in TransformedDrawContext context)
        {
            CurrentSensor.Draw(context);
        }


        private class EmptySensor : ITrafficSensor
        {
            public bool IsEnabled { get; set => throw new InvalidOperationException(); } = true;
            public float MaxDistance { get; set; } = float.MaxValue;

            public ITrafficEntity? Target => null;
            public bool IsTargetOncoming => false;
            public float DistanceToTarget => float.MaxValue;
            public float StopMargin => 0;

            public ColorRgba DebugColor { get; set; } = ColorRgba.Black;
            public string? DebugName { get; set; } = null;

            public void Dispose() { }
            public void Tick(IReadOnlyList<LanePathView> plannedRoute, TimeSpan elapsed) { }
            public void Draw(in TransformedDrawContext context) { }
        }
    }
}
