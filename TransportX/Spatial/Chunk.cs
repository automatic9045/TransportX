using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using Vortice.Mathematics;

using TransportX.Components;
using TransportX.Network;
using TransportX.Rendering;

namespace TransportX.Spatial
{
    public class Chunk : IDisposable
    {
        public static readonly int Size = 250;


        private bool IsFar = false;

        public ChunkIndex Index { get; }

        public List<TransformedModel> Models { get; } = [];
        public List<Light> Lights { get; } = [];
        public List<NetworkElement> Network { get; } = [];

        public Chunk(ChunkIndex index)
        {
            Index = index;
        }

        public void Dispose()
        {
            foreach (TransformedModel model in Models) (model as CollidableTransformedModel)?.Dispose();
            foreach (NetworkElement element in Network) element.Dispose();
        }

        public void RegisterComponents(ComponentEngine engine)
        {
            foreach (NetworkElement element in Network)
            {
                engine.Register(element.Components);

                foreach (ILanePath lanePath in element.Paths)
                {
                    engine.Register(lanePath.Components);
                }
            }
        }

        public void SetFromCamera(ChunkIndex fromCamera, int computeChunkCount)
        {
            bool isFar = computeChunkCount < int.Abs(fromCamera.X) + 1 || computeChunkCount < int.Abs(fromCamera.Z) + 1;
            if (IsFar && isFar) return;

            foreach (TransformedModel model in Models)
            {
                if (model is CollidableTransformedModel collidableModel) collidableModel.SetFromCamera(fromCamera);
            }

            foreach (NetworkElement element in Network)
            {
                foreach (TransformedModel model in element.Models)
                {
                    if (model is CollidableTransformedModel collidableModel) collidableModel.SetFromCamera(fromCamera);
                }
            }

            IsFar = isFar;
        }

        public void Draw<TCuller>(in TransformedDrawContext context, in TCuller culler) where TCuller : struct, ICullingVolume
        {
            foreach (TransformedModel model in Models)
            {
                Matrix4x4 world = (model.Pose * context.ChunkOffset.Pose).ToMatrix4x4();
                BoundingBox worldBox = BoundingBox.Transform(model.Resource.Model.BoundingBox, world);

                if (culler.Intersects(worldBox))
                {
                    model.Draw(context);
                }
            }

            foreach (NetworkElement element in Network)
            {
                element.Draw(context, culler);
            }
        }
    }
}
