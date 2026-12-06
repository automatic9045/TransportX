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

        internal void Update(byte hatValue)
        {
            IsUp = (hatValue & 0x01) != 0;
            IsRight = (hatValue & 0x02) != 0;
            IsDown = (hatValue & 0x04) != 0;
            IsLeft = (hatValue & 0x08) != 0;

            int dirX = (IsRight ? 1 : 0) - (IsLeft ? 1 : 0);
            int dirY = (IsDown ? 1 : 0) - (IsUp ? 1 : 0);

            if (dirX != 0 && dirY != 0)
            {
                const int diagonal = 70710;
                X = dirX * diagonal;
                Y = dirY * diagonal;
            }
            else
            {
                X = dirX * AxisMax;
                Y = dirY * AxisMax;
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
