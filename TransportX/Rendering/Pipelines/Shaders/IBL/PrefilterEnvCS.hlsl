TextureCube<float4> EnvironmentMap : register(t0);
SamplerState LinearSampler : register(s0);
RWTexture2DArray<float4> PrefilteredMap : register(u0);

cbuffer PrefilterConstants : register(b0)
{
    float Roughness;
    float SourceResolution;
    float2 _Padding;
};

static const float PI = 3.14159265359;
static const uint SAMPLE_COUNT = 128;

float3 GetCubeDirection(uint face, float2 uv)
{
    float u = uv.x * 2.0 - 1.0;
    float v = 1.0 - uv.y * 2.0;

    switch (face)
    {
        case 0: return normalize(float3( 1.0,  v, -u));
        case 1: return normalize(float3(-1.0,  v,  u));
        case 2: return normalize(float3( u,  1.0, -v));
        case 3: return normalize(float3( u, -1.0,  v));
        case 4: return normalize(float3( u,  v,  1.0));
        default: return normalize(float3(-u,  v, -1.0));
    }
}

float RadicalInverse_VdC(uint bits)
{
    bits = (bits << 16u) | (bits >> 16u);
    bits = ((bits & 0x55555555u) << 1u) | ((bits & 0xAAAAAAAAu) >> 1u);
    bits = ((bits & 0x33333333u) << 2u) | ((bits & 0xCCCCCCCCu) >> 2u);
    bits = ((bits & 0x0F0F0F0Fu) << 4u) | ((bits & 0xF0F0F0F0u) >> 4u);
    bits = ((bits & 0x00FF00FFu) << 8u) | ((bits & 0xFF00FF00u) >> 8u);
    return float(bits) * 2.3283064365386963e-10;
}

float2 Hammersley(uint i, uint n)
{
    return float2(float(i) / float(n), RadicalInverse_VdC(i));
}

float DistributionGGX(float nDotH, float roughness)
{
    float a = roughness * roughness;
    float a2 = a * a;
    float nDotH2 = nDotH * nDotH;
    float denom = nDotH2 * (a2 - 1.0) + 1.0;
    return a2 / max(PI * denom * denom, 0.000001);
}

float3 ImportanceSampleGGX(float2 xi, float3 n, float roughness)
{
    float a = roughness * roughness;

    float phi = 2.0 * PI * xi.x;
    float cosTheta = sqrt((1.0 - xi.y) / (1.0 + (a * a - 1.0) * xi.y));
    float sinTheta = sqrt(max(1.0 - cosTheta * cosTheta, 0.0));

    float3 h;
    h.x = cos(phi) * sinTheta;
    h.y = sin(phi) * sinTheta;
    h.z = cosTheta;

    float3 up = abs(n.y) < 0.999 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 tangent = normalize(cross(up, n));
    float3 bitangent = cross(n, tangent);

    return normalize(tangent * h.x + bitangent * h.y + n * h.z);
}

[numthreads(8, 8, 1)]
void main(uint3 dispatchThreadId : SV_DispatchThreadID)
{
    uint width, height, faces;
    PrefilteredMap.GetDimensions(width, height, faces);
    if (width <= dispatchThreadId.x || height <= dispatchThreadId.y || faces <= dispatchThreadId.z)
        return;

    float2 uv = (float2(dispatchThreadId.xy) + 0.5) / float2(width, height);
    float3 n = GetCubeDirection(dispatchThreadId.z, uv);

    if (Roughness <= 0.001)
    {
        PrefilteredMap[dispatchThreadId] = float4(EnvironmentMap.SampleLevel(LinearSampler, n, 0.0).rgb, 1.0);
        return;
    }

    float3 r = n;
    float3 v = r;

    float saTexel = 4.0 * PI / (6.0 * SourceResolution * SourceResolution);
    float3 prefilteredColor = 0.0;
    float totalWeight = 0.0;

    for (uint i = 0; i < SAMPLE_COUNT; ++i)
    {
        float2 xi = Hammersley(i, SAMPLE_COUNT);
        float3 h = ImportanceSampleGGX(xi, n, Roughness);
        float3 l = normalize(2.0 * dot(v, h) * h - v);

        float nDotL = max(dot(n, l), 0.0);
        if (0.0 < nDotL)
        {
            float nDotH = max(dot(n, h), 0.0);
            float hDotV = max(dot(h, v), 0.0);
            float d = DistributionGGX(nDotH, Roughness);
            float pdf = (d * nDotH / max(4.0 * hDotV, 0.0001)) + 0.0001;

            float saSample = 1.0 / (float(SAMPLE_COUNT) * pdf + 0.0001);
            float mipLevel = max(0.5 * log2(saSample / saTexel), 0.0);

            prefilteredColor += EnvironmentMap.SampleLevel(LinearSampler, l, mipLevel).rgb * nDotL;
            totalWeight += nDotL;
        }
    }

    prefilteredColor /= max(totalWeight, 0.0001);
    PrefilteredMap[dispatchThreadId] = float4(prefilteredColor, 1.0);
}
