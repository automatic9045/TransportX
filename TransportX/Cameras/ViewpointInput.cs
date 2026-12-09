using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Mathematics;

using TransportX.Input;

namespace TransportX.Cameras
{
    public class ViewpointInput : IDisposable
    {
        private readonly IInputClient InputClient;

        private readonly MouseButtonObserver PanButton;

        private readonly KeyObserver Driver;
        private readonly KeyObserver Passenger;
        private readonly KeyObserver Bird;
        private readonly KeyObserver Free;

        private readonly KeyObserver Forward;
        private readonly KeyObserver Backward;
        private readonly KeyObserver Reset;

        private Vector2 PanDelta = Vector2.Zero;
        private Vector2 RotateDelta = Vector2.Zero;
        private float ZoomDelta = 0;

        public SizeI ClientSize { get; set; } = SizeI.Empty;

        public ViewpointInput(IInputClient inputClient, ViewpointSet viewpoints)
        {
            InputClient = inputClient;

            InputClient.MouseScroll += OnMouseScroll;
            InputClient.MouseMove += OnMouseMove;

            PanButton = InputClient.ObserveMouseButton(MouseButton.Middle);

            Driver = ObserveKey(Key.F1, ViewpointType.Driver);
            Passenger = ObserveKey(Key.F2, ViewpointType.Passenger);
            Bird = ObserveKey(Key.F3, ViewpointType.Bird);
            Free = ObserveKey(Key.F4, ViewpointType.Free);

            Forward = InputClient.ObserveKey(Key.R);
            Forward.Pressed += keyboard => viewpoints.Current.NextPreset();

            Backward = InputClient.ObserveKey(Key.E);
            Backward.Pressed += keyboard => viewpoints.Current.PreviousPreset();

            Reset = InputClient.ObserveKey(Key.Space);
            Reset.Pressed += keyboard => viewpoints.Current.Reset();


            KeyObserver ObserveKey(Key key, ViewpointType viewpointType)
            {
                KeyObserver keyObserver = InputClient.ObserveKey(key);
                keyObserver.Pressed += keyboard => viewpoints.Type = viewpointType;
                return keyObserver;
            }
        }

        public void Dispose()
        {
            InputClient.MouseScroll -= OnMouseScroll;
            InputClient.MouseMove -= OnMouseMove;

            PanButton.Dispose();

            Driver.Dispose();
            Passenger.Dispose();
            Bird.Dispose();
            Free.Dispose();

            Forward.Dispose();
            Backward.Dispose();
            Reset.Dispose();
        }

        private void OnMouseScroll(MouseState mouse, Vector2 delta)
        {
            ZoomDelta += delta.Y;
        }

        private void OnMouseMove(MouseState mouse, Vector2 delta)
        {
            if (mouse.IsButtonPressed(MouseButton.Middle))
            {
                PanDelta += delta;
            }

            if (mouse.IsButtonPressed(MouseButton.Right))
            {
                RotateDelta += delta;
            }
        }

        public ViewpointContext Consume()
        {
            float width = int.Max(1, ClientSize.Width);
            float height = int.Max(1, ClientSize.Height);

            ViewpointContext context = new()
            {
                Pan = PanButton.IsPressed ? PanDelta / height : null,
                Rotate = new Vector2(RotateDelta.X / width, RotateDelta.Y / height),
                Zoom = ZoomDelta,
                FocusDistance = null,
            };

            PanDelta = Vector2.Zero;
            RotateDelta = Vector2.Zero;
            ZoomDelta = 0;

            return context;
        }
    }
}
