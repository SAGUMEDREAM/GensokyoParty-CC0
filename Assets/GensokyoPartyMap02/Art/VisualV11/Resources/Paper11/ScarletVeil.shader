Shader "GP/Quick36/ScarletVeil"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input {float4 pos:POSITION;float2 uv:TEXCOORD0;};
            struct Output {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.pos.xyz);
                p.y+=.28*sin(p.x*.65+_Time.y*1.2);
                o.pos=TransformWorldToHClip(p);o.uv=v.uv;return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float u=i.uv.x*6.283185;
                float strand=.47+.17*sin(u*3+_Time.y*.49)+.09*sin(u*7-_Time.y*.71);
                float density=saturate(1-abs(i.uv.y-strand)*3.9);
                float wisps=.5+.5*sin(u*4-_Time.y*.55);
                return half4(.83,.17,.28,density*density*(.12+.36*wisps));
            }
            ENDHLSL
        }
    }
}
