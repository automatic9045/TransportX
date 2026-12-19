using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using TransportX.Mathematics;

using TransportX.Physics;
using TransportX.Rendering;

namespace TransportX.Spatial
{
    public abstract class CollidableTransformedModel : TransformedModel, IDisposable
    {
        public ICollider Collider => Resource.GetCollider();

        /// <summary>
        /// 視点が位置するプレートから、このモデルが位置するプレートまでの距離を取得します。
        /// </summary>
        public ChunkIndex FromCamera { get; private set; } = ChunkIndex.Zero;

        /// <summary>
        /// 物理モデルの姿勢を物理モデル座標系のままの形で取得・設定します。
        /// </summary>
        protected abstract Pose ColliderRawPose { get; set; }

        /// <summary>
        /// 物理モデルの姿勢を、<see cref="TransformedModel"/> 座標系に変換した形で取得・設定します。
        /// </summary>
        /// <remarks>
        /// <see cref="TransformedModel"/> 座標系はモデルが位置するプレートを基準とする一方、物理モデル座標系は視点が位置するプレートを基準とするため、
        /// <see cref="ICollider.Offset"/> と <see cref="FromCamera"/> プロパティの値を参照して変換されます。
        /// </remarks>
        protected virtual Pose ColliderPose
        {
            get => Collider.OffsetInverse * ColliderRawPose * FromCamera.PoseInverse;
            set
            {
                Pose pose = Collider.Offset * value * FromCamera.Pose;
#if DEBUG
                pose = pose.Validated();
#endif
                ColliderRawPose = pose;
            }
        }

        public Pose BaseToCollider => BasePoseInverse * Collider.OffsetInverse;
        public Pose ColliderToBase => Collider.Offset * BasePose;

        protected CollidableTransformedModel(in ModelResourceSet resource, Pose basePose)
            : base(resource, basePose, false)
        {
        }

        public abstract void Dispose();

        /// <summary>
        /// 視点が位置するプレートと、このモデルが位置するプレートの位置関係を設定します。
        /// </summary>
        /// <remarks>
        /// ここで設定した値は、<see cref="TransformedModel"/> 座標系と物理モデル座標系の差を計算するために使用されます。
        /// <paramref name="fromCamera"/> パラメータの値が <see cref="FromCamera"/> プロパティと異なっている場合は、同プロパティの値を更新します。
        /// 派生クラスによっては <see cref="ColliderPose"/> プロパティの値もあわせて更新されます。
        /// </remarks>
        /// <param name="fromCamera">視点が位置するプレートから、このモデルが位置するプレートまでの距離。</param>
        /// <returns><see cref="FromCamera"/> プロパティの値が更新されたかどうか。</returns>
        public virtual bool SetFromCamera(ChunkIndex fromCamera)
        {
            if (fromCamera != FromCamera)
            {
                FromCamera = fromCamera;
                return true;
            }
            else
            {
                return false;
            }
        }

        public void Shift(ChunkIndex offset)
        {
            FromCamera += offset;
        }

        public override void Draw(in TransformedDrawContext context)
        {
            switch (context.Layer)
            {
                case RenderLayer.Normal:
                    base.Draw(context);
                    break;

                case RenderLayer.Colliders:
                {
                    if (Collider.DebugModel is null) return;

                    Matrix4x4 world = ColliderRawPose.ToMatrix4x4();
                    context.DrawModel(Collider.DebugModel, world);
                    break;
                }
            }
        }

        public override void Draw<TCuller>(in TransformedDrawContext context, in TCuller culler)
        {
            switch (context.Layer)
            {
                case RenderLayer.Normal:
                    base.Draw(context, culler);
                    break;

                case RenderLayer.Colliders:
                {
                    if (Collider.DebugModel is null) return;

                    Matrix4x4 world = ColliderRawPose.ToMatrix4x4();
                    BoundingBox worldBox = BoundingBox.Transform(Collider.DebugModel.BoundingBox, world);
                    if (!culler.Intersects(worldBox)) return;

                    context.DrawModel(Collider.DebugModel, world);
                    break;
                }
            }
        }
    }
}
