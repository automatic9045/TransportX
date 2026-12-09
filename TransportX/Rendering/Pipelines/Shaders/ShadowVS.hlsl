cbuffer ShadowConstantBuffer : register(b0, space1)
{
    float4x4 LightViewProjection;
};

struct VSInput
{
    float3 Position : POSITION0;
    float4 Color : COLOR0;
    float3 Normal : NORMAL0;
    float4 Tangent : TANGENT0;
    float2 UV : TEXCOORD;

    float4 World0 : WORLD0;
    float4 World1 : WORLD1;
    float4 World2 : WORLD2;
    float4 World3 : WORLD3;
};

struct VSOutput
{
    float4 Position : SV_POSITION;
};

VSOutput main(VSInput input)
{
    VSOutput output;
    float4x4 world = float4x4(input.World0, input.World1, input.World2, input.World3);
    float4 worldPosition = mul(float4(input.Position, 1.0), world);
    output.Position = mul(worldPosition, LightViewProjection);
    return output;
}
