// SPDX-License-Identifier: CC0-1.0
// Characters stand on the board as die-cut paper figures: cream margin, ink edge, real cast shadow.
Shader "GP/Paper11/Paper Standee"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Margin ("Paper margin (texels)", Float) = 8
        _Paper ("Paper", Color) = (.985,.955,.885,1)
        _Edge ("Ink edge", Color) = (.20,.17,.24,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off
        Pass
        {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"
            float4 _MainTex_TexelSize; float _Margin; fixed4 _Paper,_Edge;
            fixed4 Frag(v2f i):SV_Target
            {
                fixed4 art=tex2D(_MainTex,i.texcoord);
                float near=art.a,far=art.a;
                // The margin never thins below two screen pixels, so distant figures keep a clean cut.
                float2 texels=fwidth(i.texcoord)*_MainTex_TexelSize.zw;
                float span=max(texels.x,texels.y),margin=max(_Margin,2.1*span),edge=margin+max(2.6,1.15*span);
                for(int k=0;k<16;k++){
                    float s,c;sincos(k*.3926991,s,c);float2 d=float2(c,s)*_MainTex_TexelSize.xy;
                    near=max(near,tex2D(_MainTex,i.texcoord+d*margin).a);
                    near=max(near,tex2D(_MainTex,i.texcoord+d*margin*.5).a);
                    far=max(far,tex2D(_MainTex,i.texcoord+d*edge).a);
                }
                near=smoothstep(.35,.65,near);far=max(near,smoothstep(.35,.65,far));
                fixed3 colour=lerp(_Edge.rgb,_Paper.rgb,near);
                colour=lerp(colour,art.rgb,art.a);
                fixed4 result=fixed4(colour,far)*i.color;result.rgb*=result.a;return result;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            CGPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "UnitySprites.cginc"
            float4 ShadowVert(appdata_t v,out float2 uv:TEXCOORD0):SV_POSITION
            {
                uv=v.texcoord;
                float4 clip=mul(UNITY_MATRIX_VP,mul(unity_ObjectToWorld,UnityFlipSprite(v.vertex,_Flip)));
                #if UNITY_REVERSED_Z
                clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }
            fixed4 ShadowFrag(float4 position:SV_POSITION,float2 uv:TEXCOORD0):SV_Target { clip(tex2D(_MainTex,uv).a-.4);return 0; }
            ENDCG
        }
    }
}
