using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public static class ScreenMaterialFactory
    {
        public static Material Create(Material target, GPUTexture texture)
        {
            Material material = target.Clone();

            material.Metallic = 0;
            material.Roughness = 1;
            material.BaseColor = Vector4.UnitW;
            material.BaseColorTexture = TextureSlot.Empty;

            material.Emissive = Vector3.One * 1000;
            material.EmissiveTexture = new TextureSlot(texture, TextureSampleMode.Texture);

            return material;
        }
    }
}
