TextureCube<float4> EnvironmentMap : register(t0, space0);
SamplerState LinearSampler : register(s0, space0);
RWTexture2D<float4> IrradianceMap : register(u0, space1);

cbuffer IrradianceConstants : register(b0, space2)
{
    uint Face;
    uint3 _Padding;
};

static const float PI = 3.14159265359;
static const uint SAMPLE_COUNT = 256;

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

[numthreads(8, 8, 1)]
void main(uint3 dispatchThreadId : SV_DispatchThreadID)
{
    uint width, height;
    IrradianceMap.GetDimensions(width, height);
    if (width <= dispatchThreadId.x || height <= dispatchThreadId.y)
        return;

    float2 uv = (float2(dispatchThreadId.xy) + 0.5) / float2(width, height);
    float3 normal = GetCubeDirection(Face, uv);

    float3 up = abs(normal.y) < 0.999 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 right = normalize(cross(up, normal));
    up = cross(normal, right);

    float3 irradiance = 0.0;
    for (uint i = 0; i < SAMPLE_COUNT; ++i)
    {
        float2 xi = Hammersley(i, SAMPLE_COUNT);
        float phi = 2.0 * PI * xi.x;
        float cosTheta = sqrt(1.0 - xi.y);
        float sinTheta = sqrt(xi.y);

        float3 tangentSample = float3(cos(phi) * sinTheta, sin(phi) * sinTheta, cosTheta);
        float3 sampleDir = right * tangentSample.x + up * tangentSample.y + normal * tangentSample.z;

        // Filtered importance sampling mip level to suppress fireflies
        irradiance += EnvironmentMap.SampleLevel(LinearSampler, sampleDir, 2.0).rgb;
    }

    irradiance /= float(SAMPLE_COUNT);
    IrradianceMap[dispatchThreadId.xy] = float4(irradiance, 1.0);
}
