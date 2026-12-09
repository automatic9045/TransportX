Texture2D HDRTexture : register(t0, space2);
SamplerState HDRSampler : register(s0, space2);
Texture2D BloomTexture : register(t1, space2);
SamplerState BloomSampler : register(s1, space2);

cbuffer PostProcessBuffer : register(b0, space3)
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

float3 LinearToSrgb(float3 linearColor)
{
    float3 low = linearColor * 12.92;
    float3 high = 1.055 * pow(max(linearColor, 0.0), 1.0 / 2.4) - 0.055;
    return float3(
        linearColor.r <= 0.0031308 ? low.r : high.r,
        linearColor.g <= 0.0031308 ? low.g : high.g,
        linearColor.b <= 0.0031308 ? low.b : high.b);
}

float4 main(PS_IN input) : SV_TARGET
{
    float3 hdrColor = HDRTexture.Sample(HDRSampler, input.UV).rgb;
    float3 bloomColor = BloomTexture.Sample(BloomSampler, input.UV).rgb;

    hdrColor *= Exposure;
    hdrColor += bloomColor * BloomTint * BloomIntensity;

    float3 ldrColor = LottesToneMapper(hdrColor);
    ldrColor = saturate(ldrColor);

    return float4(LinearToSrgb(ldrColor), 1.0);
}
