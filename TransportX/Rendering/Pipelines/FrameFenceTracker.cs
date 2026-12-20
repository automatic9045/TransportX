using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SDL3;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Pipelines
{
    public sealed class FrameFenceTracker : IDisposable
    {
        private readonly GPUDevice Device;
        private readonly List<PendingFenceEntry> PendingFences = [];
        private readonly List<ulong> AbandonedFrameIds = [];

        private ulong CurrentFrameId = 0;
        private ulong CompletedFrameId = 0;
        private bool IsSubmitFenceRequested = false;

        public FrameFenceTracker(GPUDevice device)
        {
            Device = device;
        }

        public void Dispose()
        {
            for (int i = 0; i < PendingFences.Count; i++)
            {
                SDL.ReleaseGPUFence(Device.Handle, PendingFences[i].Fence.Handle);
            }
            PendingFences.Clear();
            AbandonedFrameIds.Clear();
        }

        public void BeginFrame()
        {
            CollectCompletedFences();
            CurrentFrameId++;
            IsSubmitFenceRequested = false;
        }

        public FrameFence Request()
        {
            IsSubmitFenceRequested = true;
            return new FrameFence(this, CurrentFrameId);
        }

        public void Submit(GPUCommandBuffer commandBuffer)
        {
            if (IsSubmitFenceRequested)
            {
                ulong frameId = CurrentFrameId;
                IsSubmitFenceRequested = false;

                GPUFence fence = new(SDL.SubmitGPUCommandBufferAndAcquireFence(commandBuffer.Handle));
                if (!fence.IsNull)
                {
                    PendingFences.Add(new PendingFenceEntry(frameId, fence));
                }
                else
                {
                    AbandonedFrameIds.Add(frameId);
                }
            }
            else
            {
                SDL.SubmitGPUCommandBuffer(commandBuffer.Handle);
            }
        }

        internal bool IsFrameCompleted(ulong frameId)
        {
            return frameId != 0 && frameId <= CompletedFrameId;
        }

        internal bool IsFrameAbandoned(ulong frameId)
        {
            return AbandonedFrameIds.Count != 0 && AbandonedFrameIds.Contains(frameId);
        }

        private void CollectCompletedFences()
        {
            for (int i = PendingFences.Count - 1; 0 <= i; i--)
            {
                PendingFenceEntry entry = PendingFences[i];
                if (SDL.QueryGPUFence(Device.Handle, entry.Fence.Handle))
                {
                    SDL.ReleaseGPUFence(Device.Handle, entry.Fence.Handle);
                    if (CompletedFrameId < entry.FrameId)
                    {
                        CompletedFrameId = entry.FrameId;
                    }
                    PendingFences.RemoveAt(i);
                }
            }
        }


        private readonly record struct PendingFenceEntry(ulong FrameId, GPUFence Fence);
    }
}
