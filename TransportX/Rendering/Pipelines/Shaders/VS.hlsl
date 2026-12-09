cbuffer SceneBuffer : register(b0, space1)
{
    float4x4 ViewProjection;
}

struct VS_IN
{
    // Per vertex
    float3 Position : POSITION0;
    float4 Color : COLOR0;
    float3 Normal : NORMAL0;
    float4 Tangent : TANGENT0;
    float2 UV : TEXCOORD;

    // Per instance
    float4 World0 : WORLD0;
    float4 World1 : WORLD1;
    float4 World2 : WORLD2;
    float4 World3 : WORLD3;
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

    float4x4 world = float4x4(input.World0, input.World1, input.World2, input.World3);
    float4 worldPosition = mul(float4(input.Position, 1.0), world);
    output.Position = mul(worldPosition, ViewProjection);
    output.ViewDepth = output.Position.w;

    output.WorldPosition = worldPosition.xyz;

    float3x3 world3x3 = (float3x3) world;
    float3x3 normalMatrix = float3x3(
        cross(world3x3[1], world3x3[2]),
        cross(world3x3[2], world3x3[0]),
        cross(world3x3[0], world3x3[1]));
    float determinant = dot(world3x3[0], normalMatrix[0]);
    normalMatrix *= (determinant < 0.0) ? -1.0 : 1.0;

    output.Normal = normalize(mul(input.Normal, normalMatrix));
    float tangentSign = (determinant < 0.0) ? -input.Tangent.w : input.Tangent.w;
    output.Tangent = float4(normalize(mul(input.Tangent.xyz, world3x3)), tangentSign);

    output.Color = input.Color;
    output.UV = input.UV;

    return output;
}
