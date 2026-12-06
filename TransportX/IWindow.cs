using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

namespace TransportX
{
    public interface IWindow : IDisposable
    {
        nint Handle { get; }
        nint Win32Hwnd { get; }
        SizeI Size { get; }
        string Title { get; set; }

        event Action? Load;
        event Action<double>? Update;
        event Action<double>? Render;
        event Action<SizeI>? Resize;
        event Action? Closing;
        event Action<SDL.Event>? EventReceived;

        void Run();
        void Close();
    }
}
