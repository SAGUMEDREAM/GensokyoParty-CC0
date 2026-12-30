// SPDX-License-Identifier: CC0-1.0
Shader "GP/Paper11/Ground Wash"
{
    Properties {_Color("Ground pigment",Color)=(.2,.28,.2,.25) _Style("Seat ring",Float)=0}
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent"}
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;float _Style;
            CBUFFER_END
            struct A {float4 p:POSITION;float2 uv:TEXCOORD0;};
            struct V {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;half fog:TEXCOORD1;};
            V Vert(A v){V o;o.clip=TransformObjectToHClip(v.p.xyz);o.uv=v.uv;o.fog=ComputeFogFactor(o.clip.z);return o;}
            half4 Frag(V i):SV_Target {
                float2 p=(i.uv-.5)*2;float r=length(p);
                float aa=max(fwidth(r),.012);
                if(_Style>.5){
                    float rim=(1-smoothstep(.86,.86+aa,r))*smoothstep(.77-aa,.77,r);
                    float shade=(1-smoothstep(.1,1.0,r))*.26;
                    return half4(MixFog(lerp(half3(.11,.15,.16),_Color.rgb,rim),i.fog),max(shade,rim*.76));
                }
                // A torn patch of tone with a crisp rim, not an airbrushed spot.
                float torn=r+.10*sin(atan2(p.y,p.x)*5+_Color.r*40)+.05*sin(atan2(p.y,p.x)*11);
                float edge=1-smoothstep(.78,.78+aa*1.5,torn);
                return half4(MixFog(_Color.rgb,i.fog),_Color.a*edge);
            }
            ENDHLSL
        }
    }
}
