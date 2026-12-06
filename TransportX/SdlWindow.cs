using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;
using Vortice.Mathematics;

namespace TransportX
{
    public class SdlWindow : IWindow
    {
        private bool IsDisposed = false;
        private bool IsRunning = false;

        public nint Handle { get; private set; }
        public nint Win32Hwnd => SDL.GetPointerProperty(SDL.GetWindowProperties(Handle), SDL.Props.WindowWin32HWNDPointer, nint.Zero);
        public SizeI Size { get; private set; }

        private string TitleKey;
        public string Title
        {
            get => TitleKey;
            set
            {
                if (TitleKey != value)
                {
                    TitleKey = value;
                    SDL.SetWindowTitle(Handle, value);
                }
            }
        }

        public event Action? Load;
        public event Action<double>? Update;
        public event Action<double>? Render;
        public event Action<SizeI>? Resize;
        public event Action? Closing;
        public event Action<SDL.Event>? EventReceived;

        public SdlWindow(string title, int width = 1280, int height = 720)
        {
            if (!SDL.Init(SDL.InitFlags.Video | SDL.InitFlags.Joystick | SDL.InitFlags.Events))
            {
                throw new InvalidOperationException($"SDL の初期化に失敗しました: {SDL.GetError()}");
            }

            Handle = SDL.CreateWindow(title, width, height, SDL.WindowFlags.Resizable);
            if (Handle == nint.Zero)
            {
                SDL.Quit();
                throw new InvalidOperationException($"ウィンドウの作成に失敗しました: {SDL.GetError()}");
            }

            TitleKey = title;
            SDL.GetWindowSize(Handle, out int actualWidth, out int actualHeight);
            Size = new SizeI(actualWidth, actualHeight);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;

            if (Handle != nint.Zero)
            {
                SDL.DestroyWindow(Handle);
                Handle = nint.Zero;
            }

            SDL.Quit();
        }

        public void Run()
        {
            IsRunning = true;
            Load?.Invoke();

            Stopwatch stopwatch = Stopwatch.StartNew();
            long previousTicks = stopwatch.ElapsedTicks;

            while (IsRunning)
            {
                while (SDL.PollEvent(out SDL.Event e))
                {
                    switch ((SDL.EventType)e.Type)
                    {
                        case SDL.EventType.Quit:
                        case SDL.EventType.WindowCloseRequested:
                            IsRunning = false;
                            break;

                        case SDL.EventType.WindowResized:
                            Size = new SizeI(e.Window.Data1, e.Window.Data2);
                            Resize?.Invoke(Size);
                            break;
                    }

                    EventReceived?.Invoke(e);
                }

                if (!IsRunning) break;

                long currentTicks = stopwatch.ElapsedTicks;
                double deltaTime = (double)(currentTicks - previousTicks) / Stopwatch.Frequency;
                previousTicks = currentTicks;

                Update?.Invoke(deltaTime);
                Render?.Invoke(deltaTime);
            }

            Closing?.Invoke();
        }

        public void Close()
        {
            IsRunning = false;
        }
    }
}
