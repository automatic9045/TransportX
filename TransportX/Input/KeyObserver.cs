using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input
{
    public class KeyObserver : IDisposable
    {
        public Key Key { get; }

        public bool IsPressed { get; private set; }

        internal event EventHandler? Disposing;

        public event KeyEventHandler? Pressed;
        public event KeyEventHandler? Released;

        public KeyObserver(Key key)
        {
            Key = key;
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
