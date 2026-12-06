using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.Input;
using SilkKey = Silk.NET.Input.Key;
using Vortice.DirectInput;

using TransportX.Input.Configuration;

namespace TransportX.Input
{
    public class InputClient : IInputClient
    {
        private readonly IInputHost InputHost;

        private readonly ConcurrentDictionary<Key, List<KeyObserver>> Keys = new();
        private readonly List<JoystickButtonObserver> JoystickButtons = [];
        private readonly List<JoystickAxisObserver> JoystickAxes = [];
        private readonly List<JoystickPovObserver> JoystickPovs = [];

        private Vector2 OldMousePosition = Vector2.NaN;

        public IReadOnlyDictionary<string, InputProfile> Profiles { get; }

        public event MouseScrollEventHandler? MouseScroll;
        public event MouseMoveEventHandler? MouseMove;

        public InputClient(IInputHost inputHost, IReadOnlyDictionary<string, InputProfile> profiles)
        {
            InputHost = inputHost;
            Profiles = profiles;

            InputHost.SilkContext.ConnectionChanged += OnSilkConnectionChanged;

            for (int i = 0; i < InputHost.SilkContext.Keyboards.Count; i++) RegisterKeyboard(InputHost.SilkContext.Keyboards[i]);
            for (int i = 0; i < InputHost.SilkContext.Mice.Count; i++) RegisterMouse(InputHost.SilkContext.Mice[i]);
        }

        private void OnSilkConnectionChanged(IInputDevice device, bool isConnected)
        {
            switch (device)
            {
                case IKeyboard keyboard:
                    if (isConnected) RegisterKeyboard(keyboard); else UnregisterKeyboard(keyboard);
                    break;

                case IMouse mouse:
                    if (isConnected) RegisterMouse(mouse); else UnregisterMouse(mouse);
                    break;
            }
        }

        private void RegisterKeyboard(IKeyboard keyboard)
        {
            keyboard.KeyDown += OnKeyDown;
            keyboard.KeyUp += OnKeyUp;
        }

        private void UnregisterKeyboard(IKeyboard keyboard)
        {
            keyboard.KeyDown -= OnKeyDown;
            keyboard.KeyUp -= OnKeyUp;
        }

        private void RegisterMouse(IMouse mouse)
        {
            mouse.Scroll += OnMouseScroll;
            mouse.MouseMove += OnMouseMove;
        }

        private void UnregisterMouse(IMouse mouse)
        {
            mouse.Scroll -= OnMouseScroll;
            mouse.MouseMove -= OnMouseMove;
        }

        private void OnKeyDown(IKeyboard keyboard, SilkKey key, int keyCode)
        {
            Key convertedKey = ConvertSilkKey(key);
            if (Keys.TryGetValue(convertedKey, out List<KeyObserver>? list))
            {
                foreach (KeyObserver observer in list)
                {
                    observer.Press(keyboard);
                }
            }
        }

        private void OnKeyUp(IKeyboard keyboard, SilkKey key, int keyCode)
        {
            Key convertedKey = ConvertSilkKey(key);
            if (Keys.TryGetValue(convertedKey, out List<KeyObserver>? list))
            {
                foreach (KeyObserver observer in list)
                {
                    observer.Release(keyboard);
                }
            }
        }

        private void OnMouseScroll(IMouse mouse, ScrollWheel delta)
        {
            MouseScroll?.Invoke(mouse, delta);
        }

        private void OnMouseMove(IMouse mouse, Vector2 position)
        {
            MouseMove?.Invoke(mouse, Vector2.IsNaN(OldMousePosition) != Vector2.Zero ? Vector2.Zero : position - OldMousePosition);
            OldMousePosition = position;
        }

        public KeyObserver ObserveKey(Key key)
        {
            KeyObserver observer = new(key);
            observer.Disposing += (sender, e) => Keys[key].Remove(observer);

            List<KeyObserver> list = Keys.GetOrAdd(key, []);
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

        public JoystickPovObserver ObserveJoystickPov(Guid deviceGuid, int povIndex)
        {
            JoystickPovObserver observer = new(deviceGuid, povIndex);
            observer.Disposing += (sender, e) => JoystickPovs.Remove(observer);

            JoystickPovs.Add(observer);
            return observer;
        }

        public void Tick(TimeSpan elapsed)
        {
            foreach (JoystickButtonObserver observer in JoystickButtons)
            {
                if (!InputHost.JoystickStates.TryGetValue(observer.DeviceGuid, out JoystickState? state)) continue;

                bool isPressed = observer.ButtonIndex < state.Buttons.Length && state.Buttons[observer.ButtonIndex];
                observer.Update(isPressed);
            }

            foreach (JoystickAxisObserver observer in JoystickAxes)
            {
                if (!InputHost.JoystickStates.TryGetValue(observer.DeviceGuid, out JoystickState? state))
                {
                    observer.IsConnected = false;
                    continue;
                }

                observer.Value = observer.AxisIndex switch
                {
                    0 => state.X,
                    1 => state.Y,
                    2 => state.Z,
                    3 => state.RotationX,
                    4 => state.RotationY,
                    5 => state.RotationZ,
                    6 => 0 < state.Sliders.Length ? state.Sliders[0] : 0,
                    7 => 1 < state.Sliders.Length ? state.Sliders[1] : 0,
                    _ => 0,
                };
                observer.IsConnected = true;
            }

            foreach (JoystickPovObserver observer in JoystickPovs)
            {
                if (!InputHost.JoystickStates.TryGetValue(observer.DeviceGuid, out JoystickState? state))
                {
                    observer.IsConnected = false;
                    continue;
                }

                int value = observer.PovIndex < state.PointOfViewControllers.Length ? state.PointOfViewControllers[observer.PovIndex] : 0;
                observer.Update(value);
                observer.IsConnected = true;
            }
        }

        private static Key ConvertSilkKey(SilkKey key) => key switch
        {
            SilkKey.A => Key.A,
            SilkKey.B => Key.B,
            SilkKey.C => Key.C,
            SilkKey.D => Key.D,
            SilkKey.E => Key.E,
            SilkKey.F => Key.F,
            SilkKey.G => Key.G,
            SilkKey.H => Key.H,
            SilkKey.I => Key.I,
            SilkKey.J => Key.J,
            SilkKey.K => Key.K,
            SilkKey.L => Key.L,
            SilkKey.M => Key.M,
            SilkKey.N => Key.N,
            SilkKey.O => Key.O,
            SilkKey.P => Key.P,
            SilkKey.Q => Key.Q,
            SilkKey.R => Key.R,
            SilkKey.S => Key.S,
            SilkKey.T => Key.T,
            SilkKey.U => Key.U,
            SilkKey.V => Key.V,
            SilkKey.W => Key.W,
            SilkKey.X => Key.X,
            SilkKey.Y => Key.Y,
            SilkKey.Z => Key.Z,

            SilkKey.Number1 => Key.Number1,
            SilkKey.Number2 => Key.Number2,
            SilkKey.Number3 => Key.Number3,
            SilkKey.Number4 => Key.Number4,
            SilkKey.Number5 => Key.Number5,
            SilkKey.Number6 => Key.Number6,
            SilkKey.Number7 => Key.Number7,
            SilkKey.Number8 => Key.Number8,
            SilkKey.Number9 => Key.Number9,
            SilkKey.Number0 => Key.Number0,

            SilkKey.Enter => Key.Enter,
            SilkKey.Escape => Key.Escape,
            SilkKey.Backspace => Key.Backspace,
            SilkKey.Tab => Key.Tab,
            SilkKey.Space => Key.Space,

            SilkKey.Minus => Key.Minus,
            SilkKey.Equal => Key.Equal,
            SilkKey.LeftBracket => Key.LeftBracket,
            SilkKey.RightBracket => Key.RightBracket,
            SilkKey.BackSlash => Key.BackSlash,
            SilkKey.World2 => Key.World2,
            SilkKey.Semicolon => Key.Semicolon,
            SilkKey.Apostrophe => Key.Apostrophe,
            SilkKey.GraveAccent => Key.GraveAccent,
            SilkKey.Comma => Key.Comma,
            SilkKey.Period => Key.Period,
            SilkKey.Slash => Key.Slash,

            SilkKey.CapsLock => Key.CapsLock,

            SilkKey.F1 => Key.F1,
            SilkKey.F2 => Key.F2,
            SilkKey.F3 => Key.F3,
            SilkKey.F4 => Key.F4,
            SilkKey.F5 => Key.F5,
            SilkKey.F6 => Key.F6,
            SilkKey.F7 => Key.F7,
            SilkKey.F8 => Key.F8,
            SilkKey.F9 => Key.F9,
            SilkKey.F10 => Key.F10,
            SilkKey.F11 => Key.F11,
            SilkKey.F12 => Key.F12,

            SilkKey.PrintScreen => Key.PrintScreen,
            SilkKey.ScrollLock => Key.ScrollLock,
            SilkKey.Pause => Key.Pause,
            SilkKey.Insert => Key.Insert,
            SilkKey.Home => Key.Home,
            SilkKey.PageUp => Key.PageUp,
            SilkKey.Delete => Key.Delete,
            SilkKey.End => Key.End,
            SilkKey.PageDown => Key.PageDown,
            SilkKey.Right => Key.Right,
            SilkKey.Left => Key.Left,
            SilkKey.Down => Key.Down,
            SilkKey.Up => Key.Up,

            SilkKey.NumLock => Key.NumLock,
            SilkKey.KeypadDivide => Key.KeypadDivide,
            SilkKey.KeypadMultiply => Key.KeypadMultiply,
            SilkKey.KeypadSubtract => Key.KeypadSubtract,
            SilkKey.KeypadAdd => Key.KeypadAdd,
            SilkKey.KeypadEnter => Key.KeypadEnter,
            SilkKey.Keypad1 => Key.Keypad1,
            SilkKey.Keypad2 => Key.Keypad2,
            SilkKey.Keypad3 => Key.Keypad3,
            SilkKey.Keypad4 => Key.Keypad4,
            SilkKey.Keypad5 => Key.Keypad5,
            SilkKey.Keypad6 => Key.Keypad6,
            SilkKey.Keypad7 => Key.Keypad7,
            SilkKey.Keypad8 => Key.Keypad8,
            SilkKey.Keypad9 => Key.Keypad9,
            SilkKey.Keypad0 => Key.Keypad0,
            SilkKey.KeypadDecimal => Key.KeypadDecimal,

            SilkKey.World1 => Key.World1,
            SilkKey.Menu => Key.Menu,
            SilkKey.KeypadEqual => Key.KeypadEqual,

            SilkKey.F13 => Key.F13,
            SilkKey.F14 => Key.F14,
            SilkKey.F15 => Key.F15,
            SilkKey.F16 => Key.F16,
            SilkKey.F17 => Key.F17,
            SilkKey.F18 => Key.F18,
            SilkKey.F19 => Key.F19,
            SilkKey.F20 => Key.F20,
            SilkKey.F21 => Key.F21,
            SilkKey.F22 => Key.F22,
            SilkKey.F23 => Key.F23,
            SilkKey.F24 => Key.F24,

            SilkKey.ControlLeft => Key.ControlLeft,
            SilkKey.ShiftLeft => Key.ShiftLeft,
            SilkKey.AltLeft => Key.AltLeft,
            SilkKey.SuperLeft => Key.SuperLeft,
            SilkKey.ControlRight => Key.ControlRight,
            SilkKey.ShiftRight => Key.ShiftRight,
            SilkKey.AltRight => Key.AltRight,
            SilkKey.SuperRight => Key.SuperRight,

            _ => Key.Unknown,
        };
    }
}
