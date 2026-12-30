// SPDX-License-Identifier: CC0-1.0
// Shared woodblock treatment: flat pigment, hand-cut tone boundaries, indigo shade, washi fibre.
#ifndef GP_PRINT_SHADING
#define GP_PRINT_SHADING
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
TEXTURE2D(_GP_RegionGround); SAMPLER(sampler_GP_RegionGround);
TEXTURE2D(_GP_RegionRoof); SAMPLER(sampler_GP_RegionRoof);
TEXTURE2D(_GP_RegionLeaf); SAMPLER(sampler_GP_RegionLeaf);
float _GP_RegionOn;

float PHash(float2 p){ float3 q=frac(float3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z); }
float PNoise(float2 p)
{
    float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(PHash(i),PHash(i+float2(1,0)),f.x),lerp(PHash(i+float2(0,1)),PHash(i+1),f.x),f.y);
}
float2 PrintPlane(float3 w,half3 n)
{
    float3 a=abs(n);
    return a.y>.62?w.xz:a.x>a.z?w.zy:w.xy;
}
half3 PrintNormal(half3 n){ return dot(n,n)<.01?half3(0,1,0):normalize(n); }
// Districts meet along a wandering cut edge instead of an airbrushed blend.
float2 RegionUV(float2 xz)
{
    float2 wander=float2(PNoise(xz*.19),PNoise(xz*.19+41))-.5;
    float2 fray=float2(PNoise(xz*.9+9),PNoise(xz*.9+77))-.5;
    return (xz+wander*8+fray*1.4+40)/160;
}
half3 RegionGround(float2 xz,half3 other){ return _GP_RegionOn>.5?SAMPLE_TEXTURE2D_LOD(_GP_RegionGround,sampler_GP_RegionGround,RegionUV(xz),0).rgb:other; }
half3 RegionRoof(float2 xz,half3 other){ return _GP_RegionOn>.5?SAMPLE_TEXTURE2D_LOD(_GP_RegionRoof,sampler_GP_RegionRoof,(xz+40)/160,0).rgb:other; }
half3 RegionLeaf(float2 xz,half3 other){ return _GP_RegionOn>.5?SAMPLE_TEXTURE2D_LOD(_GP_RegionLeaf,sampler_GP_RegionLeaf,(xz+40)/160,0).rgb:other; }

half3 PrintPigment(half3 pigment,float2 p)
{
    // Long kozo fibres plus the dry speckle left where the baren pressed lightly.
    float fibre=PNoise(p*float2(7,39))*.55+PNoise(p*float2(43,9)+13)*.45-.5;
    float dry=smoothstep(.70,.80,PNoise(p*17)*.6+PNoise(p*5.3+3)*.4);
    return pigment*(1+fibre*.13)*(1+dry*.07);
}
// Three flat impressions. wrap lifts rounded foliage; ao is screen-space contact.
half3 PrintLight(half3 pigment,float3 world,half3 n,half ao,half wrap)
{
    float2 p=PrintPlane(world,n);
    float cut=(PNoise(p*1.7)-.5)*.20+(PNoise(p*float2(9,3.1))-.5)*.12;
    Light sun=GetMainLight(TransformWorldToShadowCoord(world));
    half facing=dot(n,sun.direction)*(1-wrap)+wrap+cut*.55;
    half open=smoothstep(.44,.58,sun.shadowAttenuation+cut*.35);
    half lit=smoothstep(.30,.345,facing)*open;
    half high=smoothstep(.66,.70,facing)*open;
    half3 tone=lerp(half3(.47,.50,.68),half3(.965,.96,.97),lit);
    tone=lerp(tone,half3(1.19,1.165,1.10),high);
    half contact=smoothstep(.10,.34,1-ao+cut*.12);
    tone*=lerp(half3(1,1,1),half3(.60,.60,.74),contact);
    pigment=max(0,lerp(dot(pigment,half3(.2126,.7152,.0722)).xxx,pigment,1.12));
    // Weather and incidents recolour the light, not the pigment.
    return pigment*tone*lerp(half3(1,1,1),min(sun.color/1.12,1.25),.7);
}
#endif
