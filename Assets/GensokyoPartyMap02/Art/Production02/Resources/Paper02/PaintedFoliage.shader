Shader "GP/PaintedFoliage" {
 Properties { [MainTexture] _BaseMap("Painted leaves",2D)="white"{} [MainColor] _BaseColor("Tint",Color)=(1,1,1,1) }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  CBUFFER_START(UnityPerMaterial)
  half4 _BaseColor;
  CBUFFER_END
  float4 _GPActivePawn;
  struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
  struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float3 positionWS:TEXCOORD1;half fog:TEXCOORD2;};
  Varyings Vert(Attributes v){Varyings o;VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);o.positionCS=p.positionCS;o.positionWS=p.positionWS;o.uv=v.uv;o.fog=ComputeFogFactor(p.positionCS.z);return o;}
  ENDHLSL
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   half4 Frag(Varyings i):SV_Target {
    half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;clip(c.a-.4);
    float3 delta=i.positionWS-_GPActivePawn.xyz;
    if(_GPActivePawn.w>.5&&dot(delta,UNITY_MATRIX_V[2].xyz)>.25){
     float2 plane=float2(dot(delta,UNITY_MATRIX_V[0].xyz),dot(delta,UNITY_MATRIX_V[1].xyz));
     float fade=smoothstep(.65,1.35,length(plane/float2(1.15,1.45)));
     float noise=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));clip(fade-noise-.001);
    }
    Light light=GetMainLight();half3 color=c.rgb*(half3(.48,.51,.54)+light.color*.54);return half4(MixFog(color,i.fog),1);
   }
   ENDHLSL
  }
  Pass {
   Tags {"LightMode"="ShadowCaster"}
   ColorMask 0
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Shadow
   half4 Shadow(Varyings i):SV_Target {clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-.4);return 0;}
   ENDHLSL
  }
 }
}
