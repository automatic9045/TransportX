using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Rendering.Backend.SDL
{
    /// <summary>
    /// SDL3 ネイティブの D3D12 バックエンド（SDL 3.4.20 確認）では、サンプラーデスクリプタヒープ（2048 スロット）が
    /// レンダーパス途中で切り替わった際に FragmentStorageBuffers の再バインドがスキップされ、
    /// 旧ヒープ参照による D3D12 ERROR #554（ライト欠け・点滅）が発生する。
    /// 同一内容のバッファを 2 面持ち毎ドロー交互にバインドして dirty 扱いにすることで回避する。
    /// SDL3 側で修正されたら本クラスおよび呼び出し元（Renderer / DrawContext / Mesh）のフックを削除可能。
    /// </summary>
    internal sealed class D3D12LightBufferWorkaround : LightBuffer
    {
        private readonly GPUBuffer MirrorBuffer;
        private bool UseMirror = false;

        public D3D12LightBufferWorkaround(GPUDevice device, int capacity) : base(device, capacity)
        {
            try
            {
                MirrorBuffer = new GPUBuffer(device, new SDL3.SDL.GPUBufferCreateInfo()
                {
                    Usage = SDL3.SDL.GPUBufferUsageFlags.GraphicsStorageRead,
                    Size = (uint)(LightData.Size * capacity),
                });
            }
            catch
            {
                base.Dispose();
                throw;
            }
        }

        public static bool IsRequired(GPUDevice device)
        {
            return string.Equals(SDL3.SDL.GetGPUDeviceDriver(device.Handle), "direct3d12", StringComparison.OrdinalIgnoreCase);
        }

        private protected override void OnUpload(GPUCopyPass copyPass, in SDL3.SDL.GPUTransferBufferLocation source, uint byteSize)
        {
            SDL3.SDL.UploadToGPUBuffer(
                copyPass.Handle,
                source,
                new SDL3.SDL.GPUBufferRegion()
                {
                    Buffer = MirrorBuffer.Handle,
                    Offset = 0,
                    Size = byteSize,
                },
                true);
        }

        public override void Bind(GPURenderPass renderPass, uint slot)
        {
            UseMirror = !UseMirror;
            nint handle = UseMirror ? MirrorBuffer.Handle : Buffer.Handle;
            SDL3.SDL.BindGPUFragmentStorageBuffers(renderPass.Handle, slot, [handle], 1);
        }

        internal override void BindPerDraw(GPURenderPass renderPass, uint slot)
        {
            Bind(renderPass, slot);
        }

        public override void Dispose()
        {
            MirrorBuffer.Dispose();
            base.Dispose();
        }
    }
}
