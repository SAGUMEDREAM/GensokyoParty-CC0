// SPDX-License-Identifier: CC0-1.0
Shader "GP/Quick36/Watercolour"
{
    Properties {
        _Festival ("Spring festival", Float) = 0
        _Stream ("Flow along stream mesh", Float) = 0
        _DepthWash ("Terrain-derived depth wash", 2D) = "gray" {}
        _DeepColor ("Deep Prussian blue", Color) = (.18,.38,.53,1)
        _ShallowColor ("Shallow celadon", Color) = (.52,.70,.68,1)
        _RippleStrength ("Carved ripple lines", Range(0,1)) = .55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "PrintShading.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Festival;
        float _Stream;
        half4 _DeepColor;
        half4 _ShallowColor;
        half _RippleStrength;
        CBUFFER_END
        struct Attributes { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
        struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; };
        Varyings Vert(Attributes v)
        {
            Varyings o; o.world=TransformObjectToWorld(v.pos.xyz);
            o.clip=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.fog=ComputeFogFactor(o.clip.z);return o;
        }
        half DepthFrag(Varyings i):SV_TARGET { return i.clip.z; }
        half4 NormalFrag(Varyings i):SV_TARGET { return half4(0,1,0,1); }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            TEXTURE2D(_DepthWash); SAMPLER(sampler_DepthWash);
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.world.xz;
                float depth=SAMPLE_TEXTURE2D(_DepthWash,sampler_DepthWash,(p+40)/160).r;
                float wob=(PNoise(p*.8+_Time.y*.05)-.5)*.10+(PNoise(p*2.7)-.5)*.03;
                float d=depth+wob;
                // Four sheets of blue, each cut a little further from the shore.
                half3 mid=lerp(_DeepColor.rgb,_ShallowColor.rgb,.42);
                half3 pigment=_ShallowColor.rgb;
                pigment=lerp(pigment,lerp(mid,_ShallowColor.rgb,.45),step(.13,d));
                pigment=lerp(pigment,mid,step(.27,d));
                pigment=lerp(pigment,_DeepColor.rgb,step(.62,d));
                float lap=.045+.018*sin(_Time.y*.7+p.x*.5+p.y*.35);
                float foam=(1-smoothstep(lap,lap+.012,d))+(1-smoothstep(.006,.014,abs(d-lap-.045)))*.75;
                // Long carved ripples, broken by the hand and drifting slowly.
                float2 r=float2(p.x*.86-p.y*.25,p.y*.94+p.x*.25);
                float rowPhase=r.y*.92+sin(r.x*.55+PNoise(r*.23)*6)*.28;
                float row=floor(rowPhase);
                float run=PNoise(float2(r.x*.30+row*17.3+_Time.y*.05,row*3.1));
                float w=fwidth(rowPhase);
                float ripple=(1-smoothstep(.035,.035+w*1.5,abs(frac(rowPhase)-.5)))*smoothstep(.60,.66,run);
                pigment=lerp(pigment,pigment*half3(1.42,1.30,1.18)+.035,ripple*_RippleStrength*step(.20,d)*saturate(1.3-w*3));
                pigment=lerp(pigment,half3(.86,.84,.74),saturate(foam)*.85*step(.5,1-_Stream));
                if(_Stream>.5){
                    float cascade=saturate((1-abs(normalize(i.normal).y))*2.4);
                    float across=i.uv.x*7+PNoise(float2(i.uv.x*5,i.uv.y*.7-_Time.y*.6))*1.6;
                    float lane=abs(frac(across)-.5)*2;
                    float broken=step(.42,PNoise(float2(floor(across)*5.3,i.uv.y*.9-_Time.y*(.8+cascade))));
                    float strand=(1-smoothstep(.16,.16+fwidth(across)*2,lane))*broken;
                    pigment=lerp(mid,_ShallowColor.rgb,cascade*.8);
                    pigment=lerp(pigment,half3(.90,.90,.84),strand*(.25+.70*cascade));
                    float rim=smoothstep(.80,.84,abs(i.uv.x-.5)*2+(PNoise(p*2)-.5)*.2);
                    pigment=lerp(pigment,half3(.86,.84,.74),rim*(.35+cascade*.5));
                }
                pigment=PrintPigment(pigment,p);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                pigment*=lerp(half3(.62,.66,.78),half3(1,1,1),smoothstep(.44,.58,sun.shadowAttenuation+wob));
                pigment*=lerp(half3(1,1,1),min(sun.color/1.12,1.25),.7);
                return half4(MixFog(pigment,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalFrag
            ENDHLSL
        }
    }
}
