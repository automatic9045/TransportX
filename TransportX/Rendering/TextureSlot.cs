using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public readonly struct TextureSlot
    {
        public static readonly TextureSlot Empty = new(null, TextureSampleMode.None);


        public GPUTexture? Texture { get; } = null;
        public TextureSampleMode Mode { get; } = TextureSampleMode.None;

        public TextureSlot(GPUTexture? texture, TextureSampleMode mode)
        {
            Texture = texture;
            Mode = texture is null ? TextureSampleMode.None : mode;
        }

        public static implicit operator TextureSlot(GPUTexture? texture)
        {
            return new TextureSlot(texture, TextureSampleMode.Texture);
        }
    }
}
