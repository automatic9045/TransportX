using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Pipelines
{
    internal static class MainShaderSlots
    {
        public static class VertexConstants
        {
            public const uint Scene = 0;
        }

        public static class PixelConstants
        {
            public const uint Material = 0;
            public const uint Scene = 1;
            public const uint CSMSampling = 2;
        }

        public static class PixelTextures
        {
            public const uint BaseColor = 0;
            public const uint Normal = 1;
            public const uint ORM = 2;
            public const uint Emissive = 3;
            public const uint MaterialCount = 4;

            public const uint EnvironmentIBL = 4;
            public const uint BrdfLut = 5;
            public const uint ShadowMap = 6;
            public const uint IrradianceIBL = 7;
        }

        public static class PixelStorageBuffers
        {
            public const uint Lights = 0;
        }
    }
}
