// SPDX-License-Identifier: CC0-1.0
Shader "GP/Paper11/Cut Stone"
{
    Properties
    {
        [MainTexture] _BaseMap ("Slab scale", 2D) = "white" {}
        [MainColor] _BaseColor ("Pigment body", Color) = (.56,.57,.51,1)
        _TextureStrength ("Painted detail", Range(0,1)) = .35
        _ContactShade ("Contact depth", Range(0,1)) = .5
        _RegionTint ("District pigment", Range(0,1)) = 0
        _InkMute ("Ignore creases when inking", Range(0,1)) = 0
        _Shade ("Courtyard shade", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "PrintSurface.hlsl"
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            half4 Frag(Varyings i):SV_TARGET
            {
                half3 n=PrintNormal(i.normal);
                float2 p=PrintPlane(i.world,n);
                // Hand-laid slabs: courses drift, and each stone keeps its own width.
                float2 q=p+(float2(PNoise(p*1.3),PNoise(p*1.3+19))-.5)*.16;
                float2 grid=q*float2(1.15,2.1)*max(_BaseMap_ST.xy,float2(.01,.01));
                float row=floor(grid.y);grid.x=grid.x*(.8+.45*PHash(row+3.7))+PHash(row)*7;
                float2 c=floor(grid),f=frac(grid);
                float2 edge=min(f,1-f);float aa=max(fwidth(grid.x),fwidth(grid.y));
                float joint=1-smoothstep(.030,.030+aa*1.3,min(edge.x*1.4,edge.y));
                joint*=smoothstep(.22,.42,PNoise(p*2.3+c*.37))*saturate(1.25-aa*4);
                float variation=PHash(c+11);
                half3 pigment=_BaseColor.rgb*(variation>.72?1.07:variation<.24?.90:1);
                pigment=PrintPigment(pigment,p);
                pigment=lerp(pigment,pigment*half3(.50,.49,.56),joint*(.35+.65*_TextureStrength));
                AmbientOcclusionFactor contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 lit=PrintLight(pigment,i.world,n,contact.indirectAmbientOcclusion,0);
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
    }
}
