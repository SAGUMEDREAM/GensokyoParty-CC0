Shader "GP/PaintedLandscape" {
 Properties { _BaseMap("Painted meadow",2D)="white"{} _CliffMap("Painted stone",2D)="white"{} }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_CliffMap); SAMPLER(sampler_CliffMap);
   struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
   struct Varyings {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half fog:TEXCOORD2;};
   Varyings Vert(Attributes v){Varyings o;VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);o.positionCS=p.positionCS;o.positionWS=p.positionWS;o.normalWS=TransformObjectToWorldNormal(v.normalOS);o.fog=ComputeFogFactor(p.positionCS.z);return o;}
   half4 Frag(Varyings i):SV_Target {
    half3 n=normalize(i.normalWS);half3 weights=pow(abs(n),4);weights/=max(dot(weights,half3(1,1,1)),.0001);
    float3 p=i.positionWS*.19;
    half3 stone=SAMPLE_TEXTURE2D(_CliffMap,sampler_CliffMap,p.zy).rgb*weights.x+SAMPLE_TEXTURE2D(_CliffMap,sampler_CliffMap,p.xy).rgb*weights.z+SAMPLE_TEXTURE2D(_CliffMap,sampler_CliffMap,p.xz).rgb*weights.y;
    half3 grass=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.positionWS.xz*.055).rgb;
    half3 grass2=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(i.positionWS.z,-i.positionWS.x)*.037+7.31).rgb;
    grass=lerp(grass,grass2,.4);grass=lerp(grass,dot(grass,half3(.299,.587,.114)).xxx,.18)*half3(.85,.91,.87);
    half blend=smoothstep(.16,.39,1-n.y);
    half3 albedo=lerp(grass,stone,blend);
    Light light=GetMainLight(TransformWorldToShadowCoord(i.positionWS));half diffuse=saturate(dot(n,light.direction));
    half3 color=albedo*(half3(.47,.51,.56)+light.color*(.36+.32*diffuse)*lerp(.72,1,light.shadowAttenuation));
    return half4(MixFog(color,i.fog),1);
   }
   ENDHLSL
  }
 }
}
