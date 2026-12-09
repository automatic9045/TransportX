Texture2D AmbientTexture : register(t0, space2);
Texture2D DirectionalTexture : register(t1, space2);
Texture2D RawShadowTexture : register(t2, space2);

struct PS_IN
{
    float4 Position : SV_POSITION;
    float2 UV : TEXCOORD;
};

float4 main(PS_IN input) : SV_Target0
{
    uint width, height;
    RawShadowTexture.GetDimensions(width, height);
    int2 maxCoord = int2(width - 1, height - 1);
    int2 centerCoord = clamp(int2(input.UV * float2(width, height)), int2(0, 0), maxCoord);

    float2 centerSample = RawShadowTexture.Load(int3(centerCoord, 0)).rg;
    float centerDepth = centerSample.g;
    float currentShadow = centerSample.r;

    if (isfinite(centerDepth))
    {
        float depthThreshold = max(0.05, centerDepth * 0.02);
        float invTwoSigmaSq = 1.0 / (2.0 * depthThreshold * depthThreshold);

        const float weights[9] = { 1, 2, 1, 2, 4, 2, 1, 2, 1 };

        float spatialBlur = 0.0;
        float totalWeight = 0.0;

        [unroll]
        for (int x = -1; x <= 1; ++x)
        {
            [unroll]
            for (int y = -1; y <= 1; ++y)
            {
                int2 sampleCoord = clamp(centerCoord + int2(x, y), int2(0, 0), maxCoord);
                float2 neighbor = RawShadowTexture.Load(int3(sampleCoord, 0)).rg;
                if (!isfinite(neighbor.g))
                    continue;

                float depthDiff = neighbor.g - centerDepth;
                float depthWeight = exp(-(depthDiff * depthDiff) * invTwoSigmaSq);

                float w = weights[(x + 1) + (y + 1) * 3] * depthWeight;
                spatialBlur += neighbor.r * w;
                totalWeight += w;
            }
        }

        if (0.0 < totalWeight)
        {
            currentShadow = spatialBlur / totalWeight;
        }
    }

    float3 ambient = AmbientTexture.Load(int3(centerCoord, 0)).rgb;
    float3 directional = DirectionalTexture.Load(int3(centerCoord, 0)).rgb;
    float3 finalColor = ambient + directional * currentShadow;

    return float4(finalColor, 1.0);
}
