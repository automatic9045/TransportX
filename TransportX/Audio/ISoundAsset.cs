using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportX.Audio
{
    public interface ISoundAsset : IDisposable
    {
        public static ISoundAsset Empty = new Null();


        uint BufferId { get; }
        int Channels { get; }
        int SampleRate { get; }
        TimeSpan Duration { get; }


        private class Null : ISoundAsset
        {
            public uint BufferId => 0;
            public int Channels => 1;
            public int SampleRate => 44100;
            public TimeSpan Duration => TimeSpan.Zero;

            public void Dispose()
            {
            }
        }
    }
}
