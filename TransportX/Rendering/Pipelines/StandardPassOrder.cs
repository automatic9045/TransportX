using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Pipelines
{
    public static class StandardPassOrder
    {
        public static class Frame
        {
            public static class Offscreen
            {
                public const int Shadow = 1000;
                public const int SceneCapture = 2000;
                public const int IBL = 3000;
                public const int Scene = 4000;
            }

            public static class Present
            {
                public const int PostProcess = 1000;
                public const int Overlay = 2000;
            }
        }

        public static class View
        {
            public const int Background = 1000;
            public const int Opaque = 2000;
            public const int Transparent = 3000;
        }
    }
}
