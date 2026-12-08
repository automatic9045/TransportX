using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Input
{
    public readonly record struct JoystickInfo(Guid Guid, string Name, nint Handle);

    public interface IInputHost : IDisposable
    {
        IReadOnlyDictionary<Guid, JoystickInfo> JoystickDevices { get; }

        event Action<Key>? KeyDown;
        event Action<Key>? KeyUp;
        event Action<MouseButton>? MouseButtonDown;
        event Action<MouseButton>? MouseButtonUp;
        event MouseMoveEventHandler? MouseMove;
        event MouseScrollEventHandler? MouseScroll;

        void RefreshDevices();
        void Tick(TimeSpan elapsed);
    }
}
