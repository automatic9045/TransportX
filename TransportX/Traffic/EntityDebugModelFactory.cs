using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Traffic
{
    public static class EntityDebugModelFactory
    {
        public static WireframeDebugModel CreateDebugModel(this ITrafficEntity entity, GPUDevice device)
        {
            Vector3 min = new(-entity.Width / 2, 0, -entity.Length);
            Vector3 max = new(entity.Width / 2, entity.Height, 0);
            return WireframeDebugModel.CreateBoundingBox(device, Material.Default(), min, max);
        }
    }
}
