using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input
{
    public class JoystickHatObserver : IDisposable
    {
        public const int AxisMin = -AxisMax;
        public const int AxisNeutral = 0;
        public const int AxisMax = 100000;


        public Guid DeviceGuid { get; }
        public int HatIndex { get; }

        public bool IsConnected { get; internal set; } = false;

        public bool IsUp { get; private set; } = false;
        public bool IsRight { get; private set; } = false;
        public bool IsDown { get; private set; } = false;
        public bool IsLeft { get; private set; } = false;

        public int X { get; private set; } = 0;
        public int Y { get; private set; } = 0;

        internal event EventHandler? Disposing;

        public JoystickHatObserver(Guid deviceGuid, int hatIndex)
        {
            DeviceGuid = deviceGuid;
            HatIndex = hatIndex;
        }

        public void Dispose()
        {
            Disposing?.Invoke(this, EventArgs.Empty);
        }

        internal void Update(int hatValue)
        {
            if (hatValue == -1)
            {
                X = 0;
                Y = 0;
                IsUp = false;
                IsRight = false;
                IsDown = false;
                IsLeft = false;
            }
            else
            {
                float rad = hatValue * float.Pi / 18000;
                X = (int)(float.Sin(rad) * 100000);
                Y = (int)(-float.Cos(rad) * 100000);

                IsUp = Y < -50000;
                IsDown = 50000 < Y;
                IsRight = 50000 < X;
                IsLeft = X < -50000;
            }
        }

        public bool IsPressed(JoystickHatDirection direction)
        {
            return direction switch
            {
                JoystickHatDirection.Up => IsUp,
                JoystickHatDirection.Right => IsRight,
                JoystickHatDirection.Down => IsDown,
                JoystickHatDirection.Left => IsLeft,
                _ => false,
            };
        }

        public int GetValue(JoystickHatAxisType axis)
        {
            return axis switch
            {
                JoystickHatAxisType.X => X,
                JoystickHatAxisType.Y => Y,
                _ => 0,
            };
        }

        public IJoystickButtonObserver AsButton(JoystickHatDirection direction) => new ButtonObserver(this, direction);
        public IJoystickAxisObserver AsAxis(JoystickHatAxisType axis) => new AxisObserver(this, axis);


        private class ButtonObserver : IJoystickButtonObserver
        {
            private readonly JoystickHatObserver Source;
            private readonly JoystickHatDirection Direction;

            public bool IsPressed => Source.IsPressed(Direction);

            public ButtonObserver(JoystickHatObserver source, JoystickHatDirection direction)
            {
                Source = source;
                Direction = direction;
            }

            public void Dispose()
            {
                Source.Dispose();
            }
        }

        private class AxisObserver : IJoystickAxisObserver
        {
            private readonly JoystickHatObserver Source;
            private readonly JoystickHatAxisType Axis;

            public bool IsConnected => Source.IsConnected;
            public int Value => Source.GetValue(Axis);

            public AxisObserver(JoystickHatObserver source, JoystickHatAxisType axis)
            {
                Source = source;
                Axis = axis;
            }

            public void Dispose()
            {
                Source.Dispose();
            }
        }
    }
}
