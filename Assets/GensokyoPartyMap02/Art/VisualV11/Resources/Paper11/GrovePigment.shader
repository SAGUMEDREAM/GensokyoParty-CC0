// SPDX-License-Identifier: CC0-1.0
Shader "GP/Paper11/Grove Pigment"
{
    Properties
    {
        [MainTexture] _BaseMap ("Leaf scale", 2D) = "white" {}
        [MainColor] _BaseColor ("Pigment body", Color) = (.4,.55,.3,1)
        _TextureStrength ("Painted detail", Range(0,1)) = 0
        _ContactShade ("Contact depth", Range(0,1)) = .5
        _RegionTint ("District pigment", Range(0,1)) = 0
        _InkMute ("Ignore creases when inking", Range(0,1)) = 0
        _LeafWash ("Unused legacy leaf sheet", 2D) = "gray" {}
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
                half3 raw=PrintNormal(i.normal);
                float3 crown=normalize(float3(i.local.x*.68,(i.local.y-2.35)*1.05,i.local.z*.78));
                half3 n=normalize(lerp(TransformObjectToWorldNormal(crown),raw,.45));
                float3 root=TransformObjectToWorld(float3(0,0,0));
                half3 body=lerp(_BaseColor.rgb,RegionLeaf(root.xz,_BaseColor.rgb),_RegionTint);
                body*=.93+.16*PHash(floor(root.xz*3));
                // Overlapping leaf pads: a cellular stipple cut at one threshold, darker below each pad.
                float2 p=(abs(raw.y)>.7?i.local.xz:abs(raw.x)>abs(raw.z)?i.local.zy:i.local.xy)*float2(4.6,6.2)*max(.35,_BaseMap_ST.x);
                float2 cell=floor(p),f=frac(p);float pad=9;float2 pick=0;
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                    float2 o=float2(x,y);float2 h=float2(PHash(cell+o),PHash(cell+o+57));
                    float2 d=o+h-f;d.x+=d.y*.35;float r=dot(d,d);
                    if(r<pad){pad=r;pick=d;}
                }
                half under=smoothstep(.02,.10,pick.y+pad*.55);
                half gap=smoothstep(.30,.36,pad);
                half3 pigment=body*lerp(1.10,.83,under);
                pigment=lerp(pigment,body*half3(.56,.60,.70),gap*.75);
                pigment=PrintPigment(pigment,p*.4);
                AmbientOcclusionFactor contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 lit=PrintLight(pigment,i.world,n,lerp(1,contact.indirectAmbientOcclusion,.7),.18);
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
