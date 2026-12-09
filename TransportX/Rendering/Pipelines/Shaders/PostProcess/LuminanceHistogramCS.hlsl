Texture2D<float4> HDRTexture : register(t0, space0);
Texture2D<float2> RawShadowDepthTexture : register(t1, space0);
RWByteAddressBuffer HistogramBuffer : register(u0, space1);

static const uint BIN_COUNT = 64;
static const float MIN_LOG_LUM = -8.0;
static const float MAX_LOG_LUM = 8.0;
static const float INV_LOG_LUM_RANGE = 1.0 / (MAX_LOG_LUM - MIN_LOG_LUM);

groupshared uint LocalHistogram[BIN_COUNT];

[numthreads(16, 16, 1)]
void main(uint3 dispatchThreadId : SV_DispatchThreadID, uint groupIndex : SV_GroupIndex)
{
    if (groupIndex < BIN_COUNT)
    {
        LocalHistogram[groupIndex] = 0;
    }
    GroupMemoryBarrierWithGroupSync();

    uint width, height;
    HDRTexture.GetDimensions(width, height);

    uint2 coord = dispatchThreadId.xy * 2;
    if (coord.x < width && coord.y < height)
    {
        float depth = RawShadowDepthTexture.Load(int3(coord, 0)).g;
        if (isfinite(depth))
        {
            float3 hdr = HDRTexture.Load(int3(coord, 0)).rgb;
            float luminance = dot(hdr, float3(0.2126, 0.7152, 0.0722));
            float logLuminance = log(max(luminance, 0.0001));
            float normalized = saturate((logLuminance - MIN_LOG_LUM) * INV_LOG_LUM_RANGE);
            uint bin = min(uint(normalized * float(BIN_COUNT)), BIN_COUNT - 1);

            float2 uv = (float2(coord) + 0.5) / float2(width, height);
            float2 delta = uv - float2(0.5, 0.55);
            uint weight = uint(round(lerp(1.0, 4.0, exp(-dot(delta, delta) * 3.0))));

            InterlockedAdd(LocalHistogram[bin], weight);
        }
    }

    GroupMemoryBarrierWithGroupSync();

    if (groupIndex < BIN_COUNT && 0 < LocalHistogram[groupIndex])
    {
        HistogramBuffer.InterlockedAdd(groupIndex * 4, LocalHistogram[groupIndex]);
    }
}
