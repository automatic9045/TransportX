using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

namespace TransportX.Input
{
    public readonly struct MouseState
    {
        public SDL.MouseButtonFlags Mask { get; }

        public MouseState(SDL.MouseButtonFlags mask)
        {
            Mask = mask;
        }

        public bool IsButtonPressed(MouseButton button)
        {
            return ((uint)Mask & (1u << ((int)button - 1))) != 0;
        }
    }
}
