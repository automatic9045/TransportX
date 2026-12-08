using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Input.Configuration;

namespace TransportX.Input
{
    public interface IInputClient
    {
        IReadOnlyDictionary<string, InputProfile> Profiles { get; }

        event MouseScrollEventHandler? MouseScroll;
        event MouseMoveEventHandler? MouseMove;

        KeyObserver ObserveKey(Key key);
        MouseButtonObserver ObserveMouseButton(MouseButton button);
        JoystickButtonObserver ObserveJoystickButton(Guid deviceGuid, int buttonIndex);
        JoystickAxisObserver ObserveJoystickAxis(Guid deviceGuid, int axisIndex);
        JoystickHatObserver ObserveJoystickHat(Guid deviceGuid, int hatIndex);

        void Tick(TimeSpan elapsed);
    }
}
