using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Input.Configuration;

namespace TransportX.Input
{
    public class InputClient : IInputClient
    {
        private readonly IInputHost InputHost;

        private readonly ConcurrentDictionary<Key, List<KeyObserver>> Keys = new();
        private readonly ConcurrentDictionary<MouseButton, List<MouseButtonObserver>> MouseButtons = new();
        private readonly List<JoystickButtonObserver> JoystickButtons = [];
        private readonly List<JoystickAxisObserver> JoystickAxes = [];
        private readonly List<JoystickHatObserver> JoystickHats = [];

        public IReadOnlyDictionary<string, InputProfile> Profiles { get; }

        public event MouseScrollEventHandler? MouseScroll;
        public event MouseMoveEventHandler? MouseMove;

        public InputClient(IInputHost inputHost, IReadOnlyDictionary<string, InputProfile> profiles)
        {
            InputHost = inputHost;
            Profiles = profiles;

            InputHost.KeyDown += OnKeyDown;
            InputHost.KeyUp += OnKeyUp;
            InputHost.MouseButtonDown += OnMouseButtonDown;
            InputHost.MouseButtonUp += OnMouseButtonUp;
            InputHost.MouseMove += OnMouseMove;
            InputHost.MouseScroll += OnMouseScroll;
        }

        private void OnKeyDown(Key key)
        {
            if (Keys.TryGetValue(key, out List<KeyObserver>? list))
            {
                foreach (KeyObserver observer in list)
                {
                    observer.Press();
                }
            }
        }

        private void OnKeyUp(Key key)
        {
            if (Keys.TryGetValue(key, out List<KeyObserver>? list))
            {
                foreach (KeyObserver observer in list)
                {
                    observer.Release();
                }
            }
        }

        private void OnMouseButtonDown(MouseButton button)
        {
            if (MouseButtons.TryGetValue(button, out List<MouseButtonObserver>? list))
            {
                foreach (MouseButtonObserver observer in list)
                {
                    observer.Press();
                }
            }
        }

        private void OnMouseButtonUp(MouseButton button)
        {
            if (MouseButtons.TryGetValue(button, out List<MouseButtonObserver>? list))
            {
                foreach (MouseButtonObserver observer in list)
                {
                    observer.Release();
                }
            }
        }

        private void OnMouseScroll(MouseState mouse, Vector2 delta)
        {
            MouseScroll?.Invoke(mouse, delta);
        }

        private void OnMouseMove(MouseState mouse, Vector2 delta)
        {
            MouseMove?.Invoke(mouse, delta);
        }

        public KeyObserver ObserveKey(Key key)
        {
            KeyObserver observer = new(key);
            observer.Disposing += (sender, e) => Keys[key].Remove(observer);

            List<KeyObserver> list = Keys.GetOrAdd(key, []);
            list.Add(observer);
            return observer;
        }

        public MouseButtonObserver ObserveMouseButton(MouseButton button)
        {
            MouseButtonObserver observer = new(button);
            observer.Disposing += (sender, e) => MouseButtons[button].Remove(observer);

            List<MouseButtonObserver> list = MouseButtons.GetOrAdd(button, []);
            list.Add(observer);
            return observer;
        }

        public JoystickButtonObserver ObserveJoystickButton(Guid deviceGuid, int buttonIndex)
        {
            JoystickButtonObserver observer = new(deviceGuid, buttonIndex);
            observer.Disposing += (sender, e) => JoystickButtons.Remove(observer);

            JoystickButtons.Add(observer);
            return observer;
        }

        public JoystickAxisObserver ObserveJoystickAxis(Guid deviceGuid, int axisIndex)
        {
            JoystickAxisObserver observer = new(deviceGuid, axisIndex);
            observer.Disposing += (sender, e) => JoystickAxes.Remove(observer);

            JoystickAxes.Add(observer);
            return observer;
        }

        public JoystickHatObserver ObserveJoystickHat(Guid deviceGuid, int hatIndex)
        {
            JoystickHatObserver observer = new(deviceGuid, hatIndex);
            observer.Disposing += (sender, e) => JoystickHats.Remove(observer);

            JoystickHats.Add(observer);
            return observer;
        }

        public void Tick(TimeSpan elapsed)
        {
            foreach (JoystickButtonObserver observer in JoystickButtons)
            {
                if (!InputHost.JoystickDevices.TryGetValue(observer.DeviceGuid, out JoystickInfo device)) continue;

                bool isPressed = SDL.GetJoystickButton(device.Handle, observer.ButtonIndex);
                observer.Update(isPressed);
            }

            foreach (JoystickAxisObserver observer in JoystickAxes)
            {
                if (!InputHost.JoystickDevices.TryGetValue(observer.DeviceGuid, out JoystickInfo device))
                {
                    observer.IsConnected = false;
                    continue;
                }

                observer.Value = SDL.GetJoystickAxis(device.Handle, observer.AxisIndex);
                observer.IsConnected = true;
            }

            foreach (JoystickHatObserver observer in JoystickHats)
            {
                if (!InputHost.JoystickDevices.TryGetValue(observer.DeviceGuid, out JoystickInfo device))
                {
                    observer.IsConnected = false;
                    continue;
                }

                byte hatValue = (byte)SDL.GetJoystickHat(device.Handle, observer.HatIndex);
                observer.Update(hatValue);
                observer.IsConnected = true;
            }
        }
    }
}
