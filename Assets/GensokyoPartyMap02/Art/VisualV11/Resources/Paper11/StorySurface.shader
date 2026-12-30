// SPDX-License-Identifier: CC0-1.0
Shader "GP/Paper11/Story Surface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted surface", 2D) = "white" {}
        [MainColor] _BaseColor ("Pigment body", Color) = (.26,.35,.46,1)
        _TextureStrength ("Painted detail", Range(0,1)) = .3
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            half4 Frag(Varyings i):SV_TARGET
            {
                half3 n=PrintNormal(i.normal);
                float2 p=PrintPlane(i.world,n);
                half3 body=lerp(_BaseColor.rgb,RegionRoof(GetObjectToWorldMatrix()._m03_m23,_BaseColor.rgb),_RegionTint);
                half3 photo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // Only the value pattern of the painted sheet survives, cut to a second flat block.
                half value=dot(photo,half3(.2126,.7152,.0722));
                half carved=smoothstep(.055,.085,value)*.5+smoothstep(.17,.21,value)*.5;
                half3 pigment=body*lerp(1,lerp(.70,1.16,carved),_TextureStrength);
                pigment=PrintPigment(pigment,p);
                // Bokashi: walls gather a cool wash where they meet the ground.
                half foot=(1-smoothstep(.0,1.5,i.world.y))*(1-abs(n.y));
                pigment*=lerp(half3(1,1,1),half3(.84,.86,.93),foot*step(i.world.y,3));
                AmbientOcclusionFactor contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half3 lit=PrintLight(pigment,i.world,n,lerp(1,contact.indirectAmbientOcclusion,_ContactShade*2),0);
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
