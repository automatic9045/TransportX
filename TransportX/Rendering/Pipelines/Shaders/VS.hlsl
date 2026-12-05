cbuffer SceneBuffer : register(b0)
{
    float4x4 ViewProjection;
}

struct VS_IN
{
    // Per vertex
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float4 Normal : NORMAL0;
    float4 Tangent : TANGENT0;
    float2 UV : TEXCOORD;

    // Per instance
    float4x4 World : WORLD;
};

struct VS_OUT
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;

    float3 WorldPosition : WORLDPOS;
    float3 Normal : NORMAL;
    float4 Tangent : TANGENT;
    float2 UV : TEXCOORD0;
    float ViewDepth : TEXCOORD1;
};

VS_OUT main(VS_IN input)
{
    VS_OUT output;

    float4 worldPosition = mul(input.Position, input.World);
    output.Position = mul(worldPosition, ViewProjection);
    output.ViewDepth = output.Position.w;

    output.WorldPosition = worldPosition.xyz;

    float3x3 world3x3 = (float3x3) input.World;
    float3x3 normalMatrix = float3x3(
        cross(world3x3[1], world3x3[2]),
        cross(world3x3[2], world3x3[0]),
        cross(world3x3[0], world3x3[1]));
    float determinant = dot(world3x3[0], normalMatrix[0]);
    normalMatrix *= (determinant < 0.0) ? -1.0 : 1.0;

    output.Normal = normalize(mul(input.Normal.xyz, normalMatrix));
    float tangentSign = (determinant < 0.0) ? -input.Tangent.w : input.Tangent.w;
    output.Tangent = float4(normalize(mul(input.Tangent.xyz, world3x3)), tangentSign);

    output.Color = input.Color;
    output.UV = input.UV;

    return output;
}
