using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TransportX.Rendering.Backend.SDL;

namespace TransportX.Rendering.Backend
{
    public class LightQueue
    {
        private readonly List<Entry> Entries = [];
        private LightData[] UploadScratch = [];

        public LightQueue()
        {
        }

        public void Clear()
        {
            Entries.Clear();
        }

        public void Submit(in LightData data, float distanceSquared)
        {
            Entries.Add(new Entry(data, distanceSquared));
        }

        public int Upload(GPUDevice device, GPUCommandBuffer commandBuffer, LightBuffer lightBuffer)
        {
            if (Entries.Count == 0) return 0;

            int capacity = lightBuffer.Capacity;
            if (capacity < Entries.Count)
            {
                Entries.Sort(static (a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared));
            }

            int count = int.Min(Entries.Count, capacity);
            if (UploadScratch.Length < count)
            {
                UploadScratch = new LightData[capacity];
            }

            for (int i = 0; i < count; i++)
            {
                UploadScratch[i] = Entries[i].Data;
            }

            lightBuffer.Upload(device, commandBuffer, UploadScratch.AsSpan(0, count));
            return count;
        }


        private readonly record struct Entry(in LightData Data, float DistanceSquared);
    }
}
