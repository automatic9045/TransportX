using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using SDL3;

namespace TransportX.Input
{
    public class InputHost : IInputHost
    {
        private readonly IWindow Window;

        private readonly Dictionary<Guid, JoystickInfo> JoystickDevicesKey = [];
        public IReadOnlyDictionary<Guid, JoystickInfo> JoystickDevices => JoystickDevicesKey;

        private readonly Dictionary<uint, Guid> InstanceIdToGuid = [];

        public event Action<Key>? KeyDown;
        public event Action<Key>? KeyUp;
        public event Action<MouseButton>? MouseButtonDown;
        public event Action<MouseButton>? MouseButtonUp;
        public event MouseMoveEventHandler? MouseMove;
        public event MouseScrollEventHandler? MouseScroll;

        public InputHost(IWindow window)
        {
            Window = window;
            Window.EventReceived += OnEventReceived;

            RefreshDevices();
        }

        public void Dispose()
        {
            Window.EventReceived -= OnEventReceived;

            foreach (JoystickInfo device in JoystickDevicesKey.Values)
            {
                SDL.CloseJoystick(device.Handle);
            }

            JoystickDevicesKey.Clear();
            InstanceIdToGuid.Clear();
        }

        public void RefreshDevices()
        {
            uint[]? instanceIds = SDL.GetJoysticks(out int count);
            HashSet<uint> attachedIds = instanceIds is null ? [] : [.. instanceIds.Take(count)];

            List<uint> toRemove = [];
            foreach (uint instanceId in InstanceIdToGuid.Keys)
            {
                if (!attachedIds.Contains(instanceId))
                {
                    toRemove.Add(instanceId);
                }
            }

            foreach (uint instanceId in toRemove)
            {
                RemoveJoystick(instanceId);
            }

            if (instanceIds is not null)
            {
                for (int i = 0; i < count; i++)
                {
                    uint instanceId = instanceIds[i];
                    if (!InstanceIdToGuid.ContainsKey(instanceId))
                    {
                        AddJoystick(instanceId);
                    }
                }
            }
        }

        private unsafe void AddJoystick(uint instanceId)
        {
            if (InstanceIdToGuid.ContainsKey(instanceId)) return;

            nint handle = SDL.OpenJoystick(instanceId);
            if (handle == nint.Zero) return;

            SDL.GUID sdlGuid = SDL.GetJoystickGUID(handle);
            Guid guid = new(new ReadOnlySpan<byte>(sdlGuid.Data, 16));
            if (JoystickDevicesKey.ContainsKey(guid))
            {
                SDL.CloseJoystick(handle);
                return;
            }

            string name = SDL.GetJoystickName(handle) ?? string.Empty;
            JoystickDevicesKey.Add(guid, new JoystickInfo(guid, name, handle));
            InstanceIdToGuid.Add(instanceId, guid);
        }

        private void RemoveJoystick(uint instanceId)
        {
            if (InstanceIdToGuid.Remove(instanceId, out Guid guid))
            {
                if (JoystickDevicesKey.Remove(guid, out JoystickInfo device))
                {
                    SDL.CloseJoystick(device.Handle);
                }
            }
        }

        private void OnEventReceived(SDL.Event e)
        {
            switch ((SDL.EventType)e.Type)
            {
                case SDL.EventType.KeyDown:
                    if (!e.Key.Repeat)
                    {
                        KeyDown?.Invoke((Key)(int)e.Key.Scancode);
                    }
                    break;

                case SDL.EventType.KeyUp:
                    KeyUp?.Invoke((Key)(int)e.Key.Scancode);
                    break;

                case SDL.EventType.MouseButtonDown:
                    MouseButtonDown?.Invoke((MouseButton)e.Button.Button);
                    break;

                case SDL.EventType.MouseButtonUp:
                    MouseButtonUp?.Invoke((MouseButton)e.Button.Button);
                    break;

                case SDL.EventType.MouseMotion:
                    MouseMove?.Invoke(new MouseState(e.Motion.State), new Vector2(e.Motion.XRel, e.Motion.YRel));
                    break;

                case SDL.EventType.MouseWheel:
                {
                    SDL.MouseButtonFlags buttons = SDL.GetMouseState(out _, out _);
                    MouseScroll?.Invoke(new MouseState(buttons), new Vector2(e.Wheel.X, e.Wheel.Y));
                    break;
                }

                case SDL.EventType.JoystickAdded:
                    AddJoystick(e.JDevice.Which);
                    break;

                case SDL.EventType.JoystickRemoved:
                    RemoveJoystick(e.JDevice.Which);
                    break;
            }
        }

        public void Tick(TimeSpan elapsed)
        {
            SDL.UpdateJoysticks();
        }
    }
}
