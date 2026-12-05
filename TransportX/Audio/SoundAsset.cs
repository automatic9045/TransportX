using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using Silk.NET.OpenAL;

namespace TransportX.Audio
{
    public class SoundAsset : ISoundAsset
    {
        private const int FormatMonoFloat32 = 0x10010;
        private const int FormatStereoFloat32 = 0x10011;

        private static readonly Guid PcmSubFormat = new("00000001-0000-0010-8000-00aa00389b71");
        private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00aa00389b71");

        private readonly IAudioHost AudioHost;
        private bool IsDisposed = false;

        public uint BufferId { get; private set; }
        public int Channels { get; }
        public int SampleRate { get; }
        public TimeSpan Duration { get; }

        public unsafe SoundAsset(IAudioHost audioHost, Stream stream)
        {
            AudioHost = audioHost;

            (int channels, int sampleRate, int bitsPerSample, bool isFloat, byte[] data) = ReadWav(stream);
            if (channels is not (1 or 2))
            {
                throw new NotSupportedException($"未対応のチャンネル数です: {channels}ch");
            }

            Channels = channels;
            SampleRate = sampleRate;

            BufferId = AudioHost.AL.GenBuffer();

            if (!isFloat && bitsPerSample == 16)
            {
                BufferFormat format = channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;
                fixed (byte* pData = data)
                {
                    AudioHost.AL.BufferData(BufferId, format, pData, data.Length, sampleRate);
                }

                int bytesPerSecond = sampleRate * channels * sizeof(short);
                Duration = TimeSpan.FromSeconds((double)data.Length / bytesPerSecond);
            }
            else if (isFloat && bitsPerSample == 32)
            {
                if (AudioHost.AL.IsExtensionPresent("AL_EXT_FLOAT32"))
                {
                    BufferFormat format = (BufferFormat)(channels == 1 ? FormatMonoFloat32 : FormatStereoFloat32);
                    fixed (byte* pData = data)
                    {
                        AudioHost.AL.BufferData(BufferId, format, pData, data.Length, sampleRate);
                    }
                }
                else
                {
                    ReadOnlySpan<float> floatSamples = MemoryMarshal.Cast<byte, float>(data);
                    short[] pcmSamples = new short[floatSamples.Length];
                    for (int i = 0; i < floatSamples.Length; i++)
                    {
                        pcmSamples[i] = (short)float.Clamp(floatSamples[i] * 32767f, short.MinValue, short.MaxValue);
                    }

                    BufferFormat format = channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;
                    fixed (short* pPcm = pcmSamples)
                    {
                        AudioHost.AL.BufferData(BufferId, format, pPcm, pcmSamples.Length * sizeof(short), sampleRate);
                    }
                }

                int bytesPerSecond = sampleRate * channels * sizeof(float);
                Duration = TimeSpan.FromSeconds((double)data.Length / bytesPerSecond);
            }
            else
            {
                AudioHost.AL.DeleteBuffer(BufferId);
                BufferId = 0;
                throw new NotSupportedException($"未対応のフォーマットです: {(isFloat ? "IEEE Float" : "PCM")}, {bitsPerSample}bit");
            }
        }

        public static SoundAsset FromFile(IAudioHost audioHost, string filePath)
        {
            using FileStream fileStream = File.OpenRead(filePath);
            return new SoundAsset(audioHost, fileStream);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;

            if (BufferId != 0)
            {
                AudioHost.AL.DeleteBuffer(BufferId);
                BufferId = 0;
            }
        }

        private static (int Channels, int SampleRate, int BitsPerSample, bool IsFloat, byte[] Data) ReadWav(Stream stream)
        {
            using BinaryReader reader = new(stream, Encoding.ASCII, leaveOpen: true);

            if (stream.Length - stream.Position < 12)
            {
                throw new InvalidDataException("WAV ヘッダが短すぎます。");
            }

            string riff = new(reader.ReadChars(4));
            reader.ReadUInt32(); // file size
            string wave = new(reader.ReadChars(4));

            if (riff != "RIFF" || wave != "WAVE")
            {
                throw new InvalidDataException("RIFF/WAVE 形式ではありません。");
            }

            bool hasFmt = false;
            int channels = 0;
            int sampleRate = 0;
            int bitsPerSample = 0;
            bool isFloat = false;
            byte[]? data = null;

            while (stream.Position + 8 <= stream.Length)
            {
                string chunkId = new(reader.ReadChars(4));
                uint chunkSize = reader.ReadUInt32();
                long nextChunkPos = stream.Position + chunkSize + (chunkSize & 1);

                if (chunkId == "fmt ")
                {
                    if (chunkSize < 16)
                    {
                        throw new InvalidDataException("WAV の fmt チャンクが不正です。");
                    }

                    ushort formatTag = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32(); // avgBytesPerSec
                    reader.ReadUInt16(); // blockAlign
                    bitsPerSample = reader.ReadUInt16();

                    if (formatTag == 1)
                    {
                        isFloat = false;
                    }
                    else if (formatTag == 3)
                    {
                        isFloat = true;
                    }
                    else if (formatTag == 0xFFFE && chunkSize >= 40)
                    {
                        reader.ReadUInt16(); // cbSize
                        reader.ReadUInt16(); // validBitsPerSample
                        reader.ReadUInt32(); // channelMask
                        Guid subFormat = new(reader.ReadBytes(16));

                        if (subFormat == PcmSubFormat) isFloat = false;
                        else if (subFormat == IeeeFloatSubFormat) isFloat = true;
                        else throw new NotSupportedException($"未対応の WAV 拡張フォーマットです: {subFormat}");
                    }
                    else
                    {
                        throw new NotSupportedException($"未対応の WAV フォーマットタグです: 0x{formatTag:X4}");
                    }

                    hasFmt = true;
                }
                else if (chunkId == "data")
                {
                    data = reader.ReadBytes((int)chunkSize);
                }

                if (hasFmt && data is not null) break;
                if (nextChunkPos > stream.Length) break;
                stream.Position = nextChunkPos;
            }

            if (!hasFmt || data is null)
            {
                throw new InvalidDataException("WAV の fmt または data チャンクが見つかりませんでした。");
            }

            return (channels, sampleRate, bitsPerSample, isFloat, data);
        }
    }
}
