using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input
{
    public class MouseButtonObserver : IDisposable
    {
        public MouseButton Button { get; }

        public bool IsPressed { get; private set; }

        internal event EventHandler? Disposing;

        public event MouseButtonEventHandler? Pressed;
        public event MouseButtonEventHandler? Released;

        public MouseButtonObserver(MouseButton button)
        {
            Button = button;
        }

        public void Dispose()
        {
            Disposing?.Invoke(this, EventArgs.Empty);
        }

        internal void Press()
        {
            IsPressed = true;
            Pressed?.Invoke(this);
        }

        internal void Release()
        {
            IsPressed = false;
            Released?.Invoke(this);
        }
    }
}
