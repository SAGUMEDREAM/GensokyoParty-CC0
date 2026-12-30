// SPDX-License-Identifier: CC0-1.0
Shader "GP/Quick36/Gouache foliage"
{
    Properties { _MainTex("Painted canopy atlas",2D)="white"{} _Haze("Aerial perspective",Range(0,1))=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input {float4 pos:POSITION;float2 uv:TEXCOORD0;};
            struct Output {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;};
            TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
            float _Haze;
            Output Vert(Input v){
                Output o;float3 w=TransformObjectToWorld(v.pos.xyz);
                w.x+=.035*saturate(v.pos.y)*sin(w.z*.3+w.y*.6+_Time.y);
                o.clip=TransformWorldToHClip(w);o.uv=v.uv;return o;
            }
            half4 Frag(Output i):SV_Target{
                half4 paint=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                clip(paint.a-.48);
                half luma=dot(paint.rgb,half3(.25,.62,.13));
                half3 leaves=lerp(paint.rgb,luma.xxx,.17)*half3(.94,.91,.97);
                return half4(lerp(leaves,half3(.36,.49,.45),_Haze),1);
            }
            ENDHLSL
        }
    }
}
