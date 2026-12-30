// SPDX-License-Identifier: CC0-1.0
// Interface figures as die-cut paper: an even cream margin around the painting, whatever size it is shown at.
Shader "GP/Paper11/Paper Cut"
{
    Properties
    {
        [PerRendererData] _MainTex ("Figure", 2D) = "white" {}
        _Margin ("Paper margin in screen pixels", Range(0,12)) = 4
        _Paper ("Paper", Color) = (.965,.93,.845,1)
        _Edge ("Cut edge", Color) = (.18,.16,.22,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Margin; fixed4 _Paper,_Edge;
            struct V { float4 position:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct F { float4 position:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            F Vert(V v){ F o;o.position=UnityObjectToClipPos(v.position);o.color=v.color;o.uv=v.uv;return o; }
            float Around(float2 uv,float2 dx,float2 dy,float reach)
            {
                float most=0;
                for(int k=0;k<12;k++){
                    float2 a;sincos(k*.5235988,a.x,a.y);
                    most=max(most,tex2Dgrad(_MainTex,uv+dx*a.x*reach+dy*a.y*reach,dx,dy).a);
                }
                return most;
            }
            fixed4 Frag(F i):SV_Target
            {
                float2 dx=ddx(i.uv),dy=ddy(i.uv);
                fixed4 figure=tex2Dgrad(_MainTex,i.uv,dx,dy);
                float margin=smoothstep(.25,.6,max(figure.a,Around(i.uv,dx,dy,_Margin)));
                float edge=smoothstep(.25,.6,max(margin,Around(i.uv,dx,dy,_Margin+1.4)));
                fixed3 colour=lerp(_Edge.rgb,_Paper.rgb,margin);
                colour=lerp(colour,figure.rgb*i.color.rgb,figure.a);
                return fixed4(colour,max(edge,figure.a)*i.color.a);
            }
            ENDHLSL
        }
    }
}
