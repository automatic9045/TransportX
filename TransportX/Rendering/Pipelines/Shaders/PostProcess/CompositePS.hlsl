Texture2D HDRTexture : register(t0);
SamplerState HDRSampler : register(s0);
Texture2D BloomTexture : register(t1);
SamplerState BloomSampler : register(s1);

cbuffer PostProcessBuffer : register(b0)
{
    float BloomThreshold;
    float BloomIntensity;
    float BloomScatter;
    float BloomSoftKnee;
    float3 BloomTint;
    float Exposure;
    float ToneMapA;
    float ToneMapD;
    float ToneMapB;
    float ToneMapC;
}

struct PS_IN
{
    float4 Position : SV_POSITION;
    float2 UV : TEXCOORD;
};

float3 LottesToneMapper(float3 x)
{
    x = max(x, 0.0);
    return pow(x, ToneMapA) / (pow(x, ToneMapD) * ToneMapB + ToneMapC);
}

float4 main(PS_IN input) : SV_TARGET
{
    float3 hdrColor = HDRTexture.Sample(HDRSampler, input.UV).rgb;
    float3 bloomColor = BloomTexture.Sample(BloomSampler, input.UV).rgb;

    hdrColor *= Exposure;
    hdrColor += bloomColor * BloomTint * BloomIntensity;

    float3 ldrColor = LottesToneMapper(hdrColor);
    ldrColor = saturate(ldrColor);

    return float4(ldrColor, 1.0);
}
