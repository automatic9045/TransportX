RWTexture2D<float> LuminanceOutput : register(u0, space1);
RWByteAddressBuffer HistogramBuffer : register(u1, space1);

static const uint BIN_COUNT = 64;
static const float MIN_LOG_LUM = -8.0;
static const float MAX_LOG_LUM = 8.0;
static const float LOW_PERCENTILE = 0.10;
static const float HIGH_PERCENTILE = 0.90;

groupshared uint SharedBins[BIN_COUNT];

[numthreads(BIN_COUNT, 1, 1)]
void main(uint groupIndex : SV_GroupIndex)
{
    SharedBins[groupIndex] = HistogramBuffer.Load(groupIndex * 4);
    HistogramBuffer.Store(groupIndex * 4, 0);
    GroupMemoryBarrierWithGroupSync();

    if (groupIndex != 0)
        return;

    float totalWeight = 0.0;
    [unroll]
    for (uint i = 0; i < BIN_COUNT; ++i)
    {
        totalWeight += float(SharedBins[i]);
    }

    if (totalWeight <= 0.0)
    {
        LuminanceOutput[uint2(0, 0)] = 0.0;
        return;
    }

    float lowCut = totalWeight * LOW_PERCENTILE;
    float highCut = totalWeight * HIGH_PERCENTILE;

    float cumulative = 0.0;
    float weightedLogSum = 0.0;
    float trimmedWeight = 0.0;

    [unroll]
    for (uint j = 0; j < BIN_COUNT; ++j)
    {
        float binWeight = float(SharedBins[j]);
        float binStart = cumulative;
        float binEnd = cumulative + binWeight;
        cumulative = binEnd;

        float overlapStart = max(binStart, lowCut);
        float overlapEnd = min(binEnd, highCut);
        float contribution = max(0.0, overlapEnd - overlapStart);

        if (0.0 < contribution)
        {
            float binLogLum = lerp(MIN_LOG_LUM, MAX_LOG_LUM, (float(j) + 0.5) / float(BIN_COUNT));
            weightedLogSum += binLogLum * contribution;
            trimmedWeight += contribution;
        }
    }

    float averageLogLum = (0.0 < trimmedWeight) ? (weightedLogSum / trimmedWeight) : 0.0;
    LuminanceOutput[uint2(0, 0)] = averageLogLum;
}
