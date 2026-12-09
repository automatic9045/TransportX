Texture2D InputTexture : register(t0, space2);

SamplerState LinearSampler : register(s0, space2);

cbuffer BlurBuffer : register(b0, space3)
{
    float2 TexelSize;
    float BloomScatter;
    uint IsFirstPass;
};

struct PS_IN
{
    float4 Position : SV_POSITION;
    float2 UV : TEXCOORD;
};

float KarisWeight(float3 color)
{
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    return 1.0 / (1.0 + luma);
}

float4 main(PS_IN input) : SV_TARGET
{
    float2 uv = input.UV;
    float2 d = TexelSize;

    // Call of Duty: Advanced Warfare 13-tap downsample
    float3 a = InputTexture.Sample(LinearSampler, uv + float2(-2.0 * d.x, -2.0 * d.y)).rgb;
    float3 b = InputTexture.Sample(LinearSampler, uv + float2( 0.0,       -2.0 * d.y)).rgb;
    float3 c = InputTexture.Sample(LinearSampler, uv + float2( 2.0 * d.x, -2.0 * d.y)).rgb;

    float3 d0 = InputTexture.Sample(LinearSampler, uv + float2(-2.0 * d.x,  0.0)).rgb;
    float3 e = InputTexture.Sample(LinearSampler, uv).rgb;
    float3 f = InputTexture.Sample(LinearSampler, uv + float2( 2.0 * d.x,  0.0)).rgb;

    float3 g = InputTexture.Sample(LinearSampler, uv + float2(-2.0 * d.x,  2.0 * d.y)).rgb;
    float3 h = InputTexture.Sample(LinearSampler, uv + float2( 0.0,        2.0 * d.y)).rgb;
    float3 i = InputTexture.Sample(LinearSampler, uv + float2( 2.0 * d.x,  2.0 * d.y)).rgb;

    float3 j = InputTexture.Sample(LinearSampler, uv + float2(-d.x, -d.y)).rgb;
    float3 k = InputTexture.Sample(LinearSampler, uv + float2( d.x, -d.y)).rgb;
    float3 l = InputTexture.Sample(LinearSampler, uv + float2(-d.x,  d.y)).rgb;
    float3 m = InputTexture.Sample(LinearSampler, uv + float2( d.x,  d.y)).rgb;

    float3 result;
    if (IsFirstPass != 0)
    {
        float3 group0 = (a + b + d0 + e) * 0.25;
        float3 group1 = (b + c + e + f) * 0.25;
        float3 group2 = (d0 + e + g + h) * 0.25;
        float3 group3 = (e + f + h + i) * 0.25;
        float3 group4 = (j + k + l + m) * 0.25;

        float w0 = KarisWeight(group0) * 0.125;
        float w1 = KarisWeight(group1) * 0.125;
        float w2 = KarisWeight(group2) * 0.125;
        float w3 = KarisWeight(group3) * 0.125;
        float w4 = KarisWeight(group4) * 0.5;

        result = (group0 * w0 + group1 * w1 + group2 * w2 + group3 * w3 + group4 * w4) / max(w0 + w1 + w2 + w3 + w4, 0.0001);
    }
    else
    {
        result = e * 0.125;
        result += (a + c + g + i) * 0.03125;
        result += (b + d0 + f + h) * 0.0625;
        result += (j + k + l + m) * 0.125;
    }

    return float4(max(result, 0.0), 1.0);
}
