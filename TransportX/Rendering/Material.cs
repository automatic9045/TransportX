using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public class Material : ICloneable
    {
        public static Material Default() => new()
        {
            Name = string.Empty,

            BaseColor = Vector4.One,
            Metallic = 0,
            Roughness = 1,
            Emissive = Vector3.Zero,
        };

        public required string Name { get; set; }

        public required Vector4 BaseColor { get; set; }
        public required float Metallic { get; set; }
        public required float Roughness { get; set; }
        public required Vector3 Emissive { get; set; }

        public TextureSlot BaseColorTexture { get; set; } = TextureSlot.Empty;
        public TextureSlot NormalTexture { get; set; } = TextureSlot.Empty;
        public TextureSlot ORMTexture { get; set; } = TextureSlot.Empty;
        public TextureSlot EmissiveTexture { get; set; } = TextureSlot.Empty;

        public string? DebugName { get; set; } = null;

        public Material()
        {
        }

        public Material Clone() => new()
        {
            Name = Name,

            BaseColor = BaseColor,
            Metallic = Metallic,
            Roughness = Roughness,
            Emissive = Emissive,

            BaseColorTexture = BaseColorTexture,
            NormalTexture = NormalTexture,
            ORMTexture = ORMTexture,
            EmissiveTexture = EmissiveTexture,

            DebugName = DebugName,
        };

        object ICloneable.Clone() => Clone();
    }
}
