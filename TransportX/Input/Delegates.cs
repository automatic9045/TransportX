using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input
{
    public delegate void KeyEventHandler(KeyObserver observer);

    public delegate void MouseButtonEventHandler(MouseButtonObserver observer);
    public delegate void MouseScrollEventHandler(MouseState mouse, Vector2 delta);
    public delegate void MouseMoveEventHandler(MouseState mouse, Vector2 delta);
}
