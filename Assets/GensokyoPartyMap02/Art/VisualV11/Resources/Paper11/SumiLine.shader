// SPDX-License-Identifier: CC0-1.0
// Key-block line: drawn over opaque scenery, below the character sprites and interface.
Shader "GP/Paper11/Sumi Line"
{
    Properties { _InkStrength ("Line density", Range(0,1)) = .85 _InkWidth ("Line width", Float) = 1.2 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Sumi Line"
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D_X(_CameraNormalsTexture);
            half _InkStrength; float _InkWidth;
            float Hash(float2 p){ float3 q=frac(float3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return frac((q.x+q.y)*q.z); }
            float Noise(float2 p){ float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y); }
            float Eye(float2 uv)
            {
                float raw=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                float ortho=lerp(_ProjectionParams.y,_ProjectionParams.z,raw);
                #else
                float ortho=lerp(_ProjectionParams.z,_ProjectionParams.y,raw);
                #endif
                return unity_OrthoParams.w>.5?ortho:LinearEyeDepth(raw,_ZBufferParams);
            }
            half4 Normal(float2 uv){ return SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture,sampler_PointClamp,uv,0); }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv=i.texcoord;
                float2 pixel=1/_ScreenParams.xy;
                float unit=_ScreenParams.y/900;
                // Pressure varies along the stroke like a carved key block.
                float press=.72+.62*Noise(uv*_ScreenParams.xy/unit*.021);
                float2 o=pixel*max(1,_InkWidth*unit*press);
                float c=Eye(uv),l=Eye(uv-float2(o.x,0)),r=Eye(uv+float2(o.x,0)),d=Eye(uv-float2(0,o.y)),u=Eye(uv+float2(0,o.y));
                // Second difference: flat but steeply receding planes stay clean.
                float bend=max(abs(l+r-2*c),abs(d+u-2*c));
                // Ink the nearer sheet only, so silhouettes sit inside the shape.
                float nearer=step(c,max(max(l,r),max(d,u))-.10);
                float outline=smoothstep(.22,.42,bend)*nearer;
                half4 nc=Normal(uv),nl=Normal(uv-float2(o.x,0)),nr=Normal(uv+float2(o.x,0)),nd=Normal(uv-float2(0,o.y)),nu=Normal(uv+float2(0,o.y));
                // A crease is muted only when both sides belong to a ribbed or terrain surface.
                float crease=max((1-dot(nl.xyz,nr.xyz))*(1-saturate(min(nl.a,nr.a))),(1-dot(nd.xyz,nu.xyz))*(1-saturate(min(nd.a,nu.a))));
                float fold=smoothstep(.35,.60,crease);
                float ink=max(outline,fold*.62)*_InkStrength;
                return half4(.075,.070,.125,ink);
            }
            ENDHLSL
        }
    }
}
