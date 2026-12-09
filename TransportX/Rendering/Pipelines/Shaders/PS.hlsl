Texture2D BaseColorTexture : register(t0, space2);
SamplerState BaseColorSampler : register(s0, space2);
Texture2D NormalTexture : register(t1, space2);
SamplerState NormalSampler : register(s1, space2);
Texture2D ORMTexture : register(t2, space2);
SamplerState ORMSampler : register(s2, space2);
Texture2D EmissiveTexture : register(t3, space2);
SamplerState EmissiveSampler : register(s3, space2);

TextureCube EnvironmentIBLTexture : register(t4, space2);
SamplerState EnvironmentIBLSampler : register(s4, space2);
Texture2D BrdfLutTexture : register(t5, space2);
SamplerState BrdfLutSampler : register(s5, space2);

Texture2D ShadowMapTexture : register(t6, space2);
SamplerComparisonState ShadowSampler : register(s6, space2);
TextureCube IrradianceIBLTexture : register(t7, space2);
SamplerState IrradianceIBLSampler : register(s7, space2);

struct LightData
{
    float3 Position;
    float Range;
    float3 Color;
    uint Type;
    float3 Direction;
    float InnerConeCos;
    float OuterConeCos;
    float3 _Padding;
};

StructuredBuffer<LightData> Lights : register(t8, space2);

cbuffer MaterialBuffer : register(b0, space3)
{
    float4 BaseColor;
    float3 Emissive;
    float Roughness;
    float Metallic;
    uint BaseTextureMode;
    uint NormalTextureMode;
    uint ORMTextureMode;
    uint EmissiveTextureMode;
    float3 _Padding1;
}

cbuffer SceneBuffer : register(b1, space3)
{
    float4x4 ViewProjection;
    float3 CameraPosition;
    uint LightCount;
    float3 LightColor;
    float IBLIntensity;
    float3 LightDirection;
    float LightIntensity;
    uint PassFlags;
    uint OutputMode;
    float2 ViewportSizeInverse;
    float IBLSaturation;
    float3 _Padding2;
}

cbuffer CSMSamplingBuffer : register(b2, space3)
{
    float4x4 LightViewProjection0;
    float4x4 LightViewProjection1;
    float4x4 LightViewProjection2;
    float4x4 LightViewProjection3;
    float4 SplitDepths;
    float4 CascadeRadii;
    float4 CascadeZRanges;
    float Resolution;
    float3 _Padding5;
}

struct PS_IN
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;

    float3 WorldPosition : WORLDPOS;
    float3 Normal : NORMAL;
    float4 Tangent : TANGENT;
    float2 UV : TEXCOORD0;
    float ViewDepth : TEXCOORD1;
};

struct PS_OUT
{
    float4 Ambient : SV_Target0;
    float4 Directional : SV_Target1;
    float4 RawShadowDepth : SV_Target2;
};

static const float PI = 3.14159265359;

static const uint OUTPUTMODE_DEFERRED = 0;
static const uint OUTPUTMODE_FORWARD = 1;

static const uint PASSFLAGS_NONE = 0;
static const uint PASSFLAGS_REFLECT = 1 << 0;
static const uint PASSFLAGS_DISABLESHADOWS = 1 << 1;
static const uint PASSFLAGS_INFINITEDEPTH = 1 << 2;

static const uint TEXSAMPLEMODE_NONE = 0;
static const uint TEXSAMPLEMODE_TEXTURE = 1;
static const uint TEXSAMPLEMODE_SCREEN = 2;

float3 FresnelSchlick(float vDotH, float3 baseReflectivity)
{
    return baseReflectivity + (1.0 - baseReflectivity) * pow(max(1.0 - vDotH, 0.0), 5.0);
}

float3 FresnelSchlickRoughness(float nDotV, float3 baseReflectivity, float roughness)
{
    return baseReflectivity
        + (max(float3(1.0 - roughness, 1.0 - roughness, 1.0 - roughness), baseReflectivity) - baseReflectivity)
        * pow(max(1.0 - nDotV, 0.0), 5.0);
}

float DistributionGGX(float3 normal, float3 h, float roughness)
{
    float a = roughness * roughness;
    float a2 = a * a;
    float nDotH = max(dot(normal, h), 0.0);
    float nDotH2 = nDotH * nDotH;

    float denominator = (nDotH2 * (a2 - 1.0) + 1.0);
    denominator = PI * denominator * denominator;

    return a2 / max(denominator, 0.0000001);
}

float GeometrySchlickGGX(float nDotX, float roughness)
{
    float r = (roughness + 1.0);
    float k = (r * r) / 8.0;

    return nDotX / max(nDotX * (1.0 - k) + k, 0.0000001);
}

float GeometrySmith(float nDotV, float nDotL, float roughness)
{
    float geometryView = GeometrySchlickGGX(nDotV, roughness);
    float geometryLight = GeometrySchlickGGX(nDotL, roughness);

    return geometryLight * geometryView;
}

float3 EvaluateDirectLight(float3 normal, float3 v, float3 l, float nDotV, float3 baseColor, float3 baseReflectivity, float roughness, float metallic)
{
    float nDotL = max(dot(normal, l), 0.0);
    if (nDotL <= 0.0)
        return float3(0.0, 0.0, 0.0);

    float3 h = normalize(v + l);
    float vDotH = max(dot(v, h), 0.0);

    float d = DistributionGGX(normal, h, roughness);
    float g = GeometrySmith(nDotV, nDotL, roughness);
    float3 f = FresnelSchlick(vDotH, baseReflectivity);

    float3 specular = d * g * f / (4.0 * nDotV * nDotL + 0.0001);
    float3 diffuseRatio = (float3(1.0, 1.0, 1.0) - f) * (1.0 - metallic);

    return (diffuseRatio * baseColor / PI + specular) * nDotL;
}

float InterleavedGradientNoise(float2 screenPos)
{
    float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
    return frac(magic.z * frac(dot(screenPos, magic.xy)));
}

float SampleCascadeShadow(int cascadeIndex, float3 worldPos, float3 normal, float nDotL, float rotationAngle)
{
    float4x4 lightViewProj;
    float radius;
    float zRange;
    float pcfSpread;

    if (cascadeIndex == 0)
    {
        lightViewProj = LightViewProjection0;
        radius = CascadeRadii.x;
        zRange = CascadeZRanges.x;
        pcfSpread = 1.75;
    }
    else if (cascadeIndex == 1)
    {
        lightViewProj = LightViewProjection1;
        radius = CascadeRadii.y;
        zRange = CascadeZRanges.y;
        pcfSpread = 1.5;
    }
    else
    {
        lightViewProj = LightViewProjection2;
        radius = CascadeRadii.z;
        zRange = CascadeZRanges.z;
        pcfSpread = 1.25;
    }

    float texelSizeWorld = (radius * 2.0) / Resolution;

    float sinTheta = sqrt(saturate(1.0 - nDotL * nDotL));
    float normalOffsetScale = (cascadeIndex == 0) ? 1.25 : 1.0;
    float normalOffset = texelSizeWorld * (0.25 + sinTheta * normalOffsetScale);

    float3 biasedWorldPos = worldPos + (normal * normalOffset);

    float4 lightSpacePos = mul(float4(biasedWorldPos, 1.0), lightViewProj);
    float3 projCoords = lightSpacePos.xyz / lightSpacePos.w;

    projCoords.x = projCoords.x * 0.5 + 0.5;
    projCoords.y = projCoords.y * -0.5 + 0.5;
    if (projCoords.x < 0.0 || 1.0 < projCoords.x || projCoords.y < 0.0 || 1.0 < projCoords.y || projCoords.z < 0.0 || 1.0 < projCoords.z)
        return 1.0;

    float depthBias = (texelSizeWorld * 0.02) / max(zRange, 1.0);
    float compareDepth = projCoords.z - depthBias;

    float texelSizeUV = 1.0 / Resolution;
    float shadow = 0.0;

    const int numSamples = 16;
    const float goldenAngle = 2.39996323;
    [unroll]
    for (int i = 0; i < numSamples; ++i)
    {
        float r = sqrt((float(i) + 0.5) / float(numSamples));
        float theta = float(i) * goldenAngle + rotationAngle;

        float s, c;
        sincos(theta, s, c);
        float2 offset = float2(c, s) * r;

        float2 sampleCoord = clamp(projCoords.xy + offset * texelSizeUV * pcfSpread, float2(0.5 * texelSizeUV, 0.0), float2(1.0 - 0.5 * texelSizeUV, 1.0));
        float2 atlasUV = float2((sampleCoord.x + float(cascadeIndex)) / 3.0, sampleCoord.y);
        shadow += ShadowMapTexture.SampleCmpLevelZero(ShadowSampler, atlasUV, compareDepth);
    }

    return shadow / float(numSamples);
}

float CalculateShadow(float3 worldPos, float3 normal, float3 lightDir, float viewDepth, float2 screenPos)
{
    if (SplitDepths.z <= viewDepth)
        return 1.0;

    float3 l = normalize(-lightDir);
    float nDotL = dot(normal, l);
    if (nDotL <= 0.0)
        return 0.0;

    int cascadeIndex = 0;
    if (SplitDepths.x < viewDepth)
        cascadeIndex = 1;
    if (SplitDepths.y < viewDepth)
        cascadeIndex = 2;

    float angle = InterleavedGradientNoise(screenPos) * (2.0 * PI);
    float shadow = SampleCascadeShadow(cascadeIndex, worldPos, normal, nDotL, angle);

    const float blendRatio = 0.12;
    if (cascadeIndex == 0)
    {
        float blendStart = SplitDepths.x * (1.0 - blendRatio);
        if (blendStart < viewDepth)
        {
            float t = saturate((viewDepth - blendStart) / (SplitDepths.x - blendStart));
            float nextShadow = SampleCascadeShadow(1, worldPos, normal, nDotL, angle);
            shadow = lerp(shadow, nextShadow, t);
        }
    }
    else if (cascadeIndex == 1)
    {
        float blendStart = SplitDepths.y * (1.0 - blendRatio);
        if (blendStart < viewDepth)
        {
            float t = saturate((viewDepth - blendStart) / (SplitDepths.y - blendStart));
            float nextShadow = SampleCascadeShadow(2, worldPos, normal, nDotL, angle);
            shadow = lerp(shadow, nextShadow, t);
        }
    }
    else
    {
        float fadeStart = SplitDepths.z * (1.0 - blendRatio);
        if (fadeStart < viewDepth)
        {
            float t = saturate((viewDepth - fadeStart) / (SplitDepths.z - fadeStart));
            shadow = lerp(shadow, 1.0, t);
        }
    }

    return shadow;
}

float2 GetTextureUV(PS_IN input, uint sampleMode)
{
    switch (sampleMode)
    {
        case TEXSAMPLEMODE_TEXTURE:
            return input.UV;
        case TEXSAMPLEMODE_SCREEN:
            return input.Position.xy * ViewportSizeInverse;
        default:
            return float2(0, 0);
    }
}

PS_OUT main(PS_IN input)
{
    float4 baseColor = BaseColor * input.Color;
    if (BaseTextureMode != TEXSAMPLEMODE_NONE)
    {
        float2 uv = GetTextureUV(input, BaseTextureMode);
        baseColor *= BaseColorTexture.Sample(BaseColorSampler, uv);
    }

    clip(baseColor.a - 0.25);

    float3 geometricNormal = normalize(input.Normal);
    float3 normal = geometricNormal;
    if (NormalTextureMode != TEXSAMPLEMODE_NONE)
    {
        float2 uv = GetTextureUV(input, NormalTextureMode);
        float3 tangentNormal = NormalTexture.Sample(NormalSampler, uv).xyz * 2.0 - 1.0;

        float3 tangent = normalize(input.Tangent.xyz);
        tangent = normalize(tangent - dot(tangent, normal) * normal);

        float3 binormal = cross(normal, tangent) * input.Tangent.w;

        float3x3 tbn = float3x3(tangent, binormal, normal);
        normal = normalize(mul(tangentNormal, tbn));
    }

    float occlusion = 1.0;
    float roughness = Roughness;
    float metallic = Metallic;

    if (ORMTextureMode != TEXSAMPLEMODE_NONE)
    {
        float2 uv = GetTextureUV(input, ORMTextureMode);
        float4 orm = ORMTexture.Sample(ORMSampler, uv);
        occlusion = orm.r;
        roughness *= orm.g;
        metallic *= orm.b;
    }

    float3 emissive = Emissive;
    if (EmissiveTextureMode != TEXSAMPLEMODE_NONE)
    {
        float2 uv = GetTextureUV(input, EmissiveTextureMode);
        emissive *= EmissiveTexture.Sample(EmissiveSampler, uv).rgb;
    }

    float3 v = normalize(CameraPosition - input.WorldPosition); // View
    float3 l = normalize(-LightDirection); // Light
    float3 r = reflect(-v, normal); // Reflection (for IBL)

    float nDotV = max(dot(normal, v), 0.0);

    float3 baseReflectivity = float3(0.04, 0.04, 0.04);
    baseReflectivity = lerp(baseReflectivity, baseColor.rgb, metallic);

    float shadow = 1.0;
    if ((PassFlags & PASSFLAGS_DISABLESHADOWS) == 0)
    {
        shadow = CalculateShadow(input.WorldPosition, geometricNormal, LightDirection, input.ViewDepth, input.Position.xy);
    }

    float3 radianceOutUnshadowed = EvaluateDirectLight(normal, v, l, nDotV, baseColor.rgb, baseReflectivity, roughness, metallic) * LightColor * LightIntensity;

    float3 localLighting = float3(0.0, 0.0, 0.0);
    for (uint i = 0; i < LightCount; ++i)
    {
        LightData light = Lights[i];
        float3 toLight = light.Position - input.WorldPosition;
        float distSq = dot(toLight, toLight);
        float rangeSq = light.Range * light.Range;
        if (rangeSq <= distSq)
            continue;

        float dist = sqrt(max(distSq, 0.000001));
        float3 lightDir = toLight / dist;

        float ratio = dist / light.Range;
        float ratio2 = ratio * ratio;
        float window = saturate(1.0 - ratio2 * ratio2);
        float attenuation = (window * window) / max(distSq, 0.01);

        if (light.Type == 1u)
        {
            float cosTheta = dot(-lightDir, light.Direction);
            float denom = max(light.InnerConeCos - light.OuterConeCos, 0.0001);
            float spotT = saturate((cosTheta - light.OuterConeCos) / denom);
            attenuation *= spotT * spotT * (3.0 - 2.0 * spotT);
        }

        if (attenuation <= 0.0)
            continue;

        localLighting += EvaluateDirectLight(normal, v, lightDir, nDotV, baseColor.rgb, baseReflectivity, roughness, metallic) * light.Color * attenuation;
    }

    float3 diffuseIBLRatio = (1.0 - FresnelSchlickRoughness(nDotV, baseReflectivity, roughness)) * (1.0 - metallic);

    static const float MAX_PREFILTER_MIP_LEVEL = 4.0;
    static const float3 LUMINANCE_COEFFICIENTS = float3(0.2126, 0.7152, 0.0722);

    float3 irradiance = IrradianceIBLTexture.SampleLevel(IrradianceIBLSampler, normal, 0.0).rgb;
    float3 grayIrradiance = dot(irradiance, LUMINANCE_COEFFICIENTS);
    irradiance = lerp(grayIrradiance, irradiance, IBLSaturation);
    float3 diffuseIBL = irradiance * baseColor.rgb;

    float3 prefilteredColor = EnvironmentIBLTexture.SampleLevel(EnvironmentIBLSampler, r, roughness * MAX_PREFILTER_MIP_LEVEL).rgb;
    float3 grayPrefiltered = dot(prefilteredColor, LUMINANCE_COEFFICIENTS);
    prefilteredColor = lerp(grayPrefiltered, prefilteredColor, IBLSaturation);

    float2 envBRDF = BrdfLutTexture.Sample(BrdfLutSampler, float2(nDotV, saturate(1.0 - roughness))).rg;
    float3 specularIBL = prefilteredColor * (baseReflectivity * envBRDF.x + envBRDF.y);

    float3 ambient = (diffuseIBLRatio * diffuseIBL + specularIBL) * occlusion * IBLIntensity;
    float3 ambientPlusEmissive = ambient + emissive + localLighting;

    PS_OUT output = (PS_OUT)0;
    switch (OutputMode)
    {
        case OUTPUTMODE_DEFERRED:
            output.Ambient = float4(ambientPlusEmissive, baseColor.a);
            output.Directional = float4(radianceOutUnshadowed, 1.0);
            break;
        case OUTPUTMODE_FORWARD:
            output.Ambient = float4(ambientPlusEmissive + radianceOutUnshadowed * shadow, baseColor.a);
            output.Directional = float4(0, 0, 0, 0);
            break;
    }

    output.RawShadowDepth = (PassFlags & PASSFLAGS_INFINITEDEPTH) != 0 ? float4(1.0, asfloat(0x7F800000), 0.0, 0.0) : float4(shadow, input.ViewDepth, 0.0, 0.0);
    return output;
}
