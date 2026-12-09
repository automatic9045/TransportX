using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering
{
    public class ModelBundle : IModelBundle
    {
        public static ModelBundle Empty(string key) => new(key, new Dictionary<string, ModelResourceSet>(), Enumerable.Empty<GPUTexture>());


        protected readonly IEnumerable<GPUTexture> Textures;

        public string Key { get; }
        public IReadOnlyDictionary<string, ModelResourceSet> Models { get; }

        public ModelBundle(string key, IReadOnlyDictionary<string, ModelResourceSet> models, IEnumerable<GPUTexture> textures)
        {
            Key = key;
            Models = models;
            Textures = textures;
        }

        public void Dispose()
        {
            foreach (ModelResourceSet model in Models.Values)
            {
                model.Dispose();
            }

            foreach (GPUTexture texture in Textures)
            {
                texture.Dispose();
            }
        }
    }
}
