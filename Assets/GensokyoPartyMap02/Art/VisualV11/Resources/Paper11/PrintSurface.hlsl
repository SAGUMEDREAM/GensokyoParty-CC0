// SPDX-License-Identifier: CC0-1.0
// One constant buffer and one set of depth passes for every printed solid.
#ifndef GP_PRINT_SURFACE
#define GP_PRINT_SURFACE
#include "PrintShading.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half _TextureStrength;
half _ContactShade;
half _RegionTint;
half _InkMute;
CBUFFER_END
struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; float3 local:TEXCOORD4; half3 localNormal:TEXCOORD5; };
Varyings Vert(Attributes v)
{
    Varyings o; UNITY_SETUP_INSTANCE_ID(v);
    o.world=TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(v.normalOS);
    o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
    o.fog=ComputeFogFactor(o.positionCS.z);
    o.local=v.positionOS.xyz;o.localNormal=v.normalOS;
    return o;
}
half DepthFrag(Varyings i):SV_TARGET { return i.positionCS.z; }
// Alpha tells the line pass to ignore creases on finely ribbed surfaces such as tiled roofs.
half4 NormalFrag(Varyings i):SV_TARGET { return half4(PrintNormal(i.normal),_InkMute); }
float3 _LightDirection;
float3 _LightPosition;
float4 ShadowVert(Attributes v):SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(v);
    float3 world=TransformObjectToWorld(v.positionOS.xyz);
    float3 normal=TransformObjectToWorldNormal(v.normalOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirection=normalize(_LightPosition-world);
    #else
    float3 lightDirection=_LightDirection;
    #endif
    float4 clip=TransformWorldToHClip(ApplyShadowBias(world,normal,lightDirection));
    #if UNITY_REVERSED_Z
    clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
    #else
    clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
    #endif
    return clip;
}
half4 ShadowFrag():SV_TARGET { return 0; }
#endif
