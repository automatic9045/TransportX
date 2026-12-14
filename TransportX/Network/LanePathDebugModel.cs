using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering;

namespace TransportX.Network
{
    public class LanePathDebugModel : WireframeDebugModel
    {
        protected readonly Mesh SpineMesh;
        protected readonly Mesh? WingMesh;

        public override ColorRgba Color
        {
            get => field;
            set
            {
                field = value;
                SpineMesh.Material.BaseColor = field;
                if (WingMesh is not null) WingMesh.Material.BaseColor = new ColorRgba(field.Color, field.Alpha * 0.3f);
            }
        } = ColorRgba.White;

        public LanePathDebugModel(Mesh spineMesh, Mesh? wingMesh)
            : base(wingMesh is null ? [spineMesh] : [spineMesh, wingMesh])
        {
            SpineMesh = spineMesh;
            WingMesh = wingMesh;
        }
    }
}
