Shader "GP/Paper11/Moving Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half slope : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.vertex.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=v.uv;
                o.slope=1-abs(TransformObjectToWorldNormal(v.normal).y);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float across=i.uv.x;
                float by=i.uv.y-_Time.y*lerp(.86,1.85,i.slope);
                float edge=1-abs(2*across-1);
                float wavelength=by*4.4+sin(across*17)*.49+sin(i.world.x*2.2+i.world.z)*.33;
                float waves=smoothstep(.79,.98,sin(wavelength))*(.10+.74*smoothstep(.25,.88,sin(i.world.x*3+i.world.z*1.1+by*1.47)));
                half3 deep=half3(.021,.228,.289);
                half3 shallow=half3(.105,.492,.497);
                half3 color=lerp(shallow,deep,smoothstep(.03,.48,edge));
                color=lerp(color,half3(.085,.45,.58),i.slope*.79);
                float foam=max((1-smoothstep(.018,.085,edge))*smoothstep(.16,.94,sin(by*6.4)),waves);
                color=lerp(color,half3(.62,.91,.93),foam*.52);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
