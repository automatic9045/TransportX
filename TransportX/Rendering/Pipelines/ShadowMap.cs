using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend;
using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    public class ShadowMap : IDisposable
    {
        public int Resolution { get; }
        public int CascadeCount { get; }
        public GPUTexture Texture { get; }

        public ShadowMap(GPUDevice device, int resolution, int cascadeCount)
        {
            Resolution = resolution;
            CascadeCount = cascadeCount;

            uint tileSize = (uint)(resolution <= 0 ? 1 : resolution);
            uint atlasWidth = tileSize * (uint)CascadeCount;

            Texture = new GPUTexture(device, new SDL.GPUTextureCreateInfo()
            {
                Type = SDL.GPUTextureType.TextureType2D,
                Format = SDL.GPUTextureFormat.D32Float,
                Usage = SDL.GPUTextureUsageFlags.DepthStencilTarget | SDL.GPUTextureUsageFlags.Sampler,
                Width = atlasWidth,
                Height = tileSize,
                LayerCountOrDepth = 1,
                NumLevels = 1,
                SampleCount = SDL.GPUSampleCount.SampleCount1,
            });

            if (resolution <= 0)
            {
                GPUCommandBuffer cmd = new(SDL.AcquireGPUCommandBuffer(device.Handle));
                SDL.GPUDepthStencilTargetInfo depthTarget = new()
                {
                    Texture = Texture.Handle,
                    ClearDepth = 1.0f,
                    LoadOp = SDL.GPULoadOp.Clear,
                    StoreOp = SDL.GPUStoreOp.Store,
                    StencilLoadOp = SDL.GPULoadOp.DontCare,
                    StencilStoreOp = SDL.GPUStoreOp.DontCare,
                };
                GPURenderPass renderPass = new(SDL.BeginGPURenderPass(cmd.Handle, [], 0, depthTarget));
                SDL.EndGPURenderPass(renderPass.Handle);
                SDL.SubmitGPUCommandBuffer(cmd.Handle);
            }
        }

        public void Dispose()
        {
            Texture.Dispose();
        }
    }
}
