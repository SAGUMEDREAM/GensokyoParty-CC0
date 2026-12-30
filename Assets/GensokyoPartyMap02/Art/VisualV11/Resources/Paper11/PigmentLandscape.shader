// SPDX-License-Identifier: CC0-1.0
Shader "GP/Paper11/Pigment Landscape"
{
    Properties { _Festival ("Spring festival", Float) = 0
        _QuickValley ("Quick valley pigment", Range(0,1)) = 0
        _Meadow ("Unused legacy meadow", 2D) = "white" {}
        _GrassLight ("Meadow sun pigment", Color) = (.60,.66,.38,1)
        _GrassDeep ("Meadow cool pigment", Color) = (.40,.52,.34,1)
        _MeadowDetail ("Brushed grass marks", Range(0,1)) = .48
        _Shade ("Canopy shade", 2D) = "black" {}
        _StoneWash ("Unused legacy rock", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "PrintShading.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _QuickValley;
        float _Festival;
        half4 _GrassLight;
        half4 _GrassDeep;
        half _MeadowDetail;
        CBUFFER_END
        struct Attributes { float4 vertex:POSITION; float3 normal:NORMAL; };
        struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half fog:TEXCOORD2; };
        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.world=TransformObjectToWorld(v.vertex.xyz);
            o.clip=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(v.normal);
            o.fog=ComputeFogFactor(o.clip.z);
            return o;
        }
        half DepthFrag(Varyings i):SV_TARGET { return i.clip.z; }
        half4 NormalFrag(Varyings i):SV_TARGET { return half4(PrintNormal(i.normal),1); }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            // Three-stroke tufts in loose drifts, the shorthand a print carver uses for grass.
            float Tufts(float2 p,float drift)
            {
                float2 g=p*1.15,cell=floor(g),f=frac(g)-.5;
                float seed=PHash(cell);
                f-=(float2(PHash(cell+7),PHash(cell+23))-.5)*.5;
                float aa=fwidth(g.x)+fwidth(g.y),mark=0;
                for(int k=-1;k<=1;k++){
                    float lean=k*.55+(seed-.5)*.3;
                    float2 q=float2(f.x-k*.055-lean*max(f.y,0)*.5,f.y);
                    float height=k==0?.24:.16;
                    float body=step(0,q.y)*step(q.y,height);
                    float width=.026*(1-q.y/height);
                    mark=max(mark,body*(1-smoothstep(width,width+aa*.6,abs(q.x))));
                }
                return mark*step(.46,seed*.55+drift*.75)*saturate(1.3-aa*7);
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=PrintNormal(i.normal);
                float2 p=i.world.xz;float h=i.world.y;
                float broad=PNoise(p*.075)*.7+PNoise(p*.21+5)*.3;
                half3 ground=RegionGround(p,lerp(_GrassDeep.rgb,_GrassLight.rgb,.55));
                // Two overlapping impressions give the field its patchwork; edges stay crisp.
                float wob=(PNoise(p*1.6)-.5)*.06;
                half3 turf=ground;
                turf*=lerp(half3(1,1,1),half3(.86,.91,.90),smoothstep(.43,.45,broad+wob));
                turf*=lerp(half3(1,1,1),half3(1.10,1.07,.95),smoothstep(.36,.345,broad+wob));
                float drift=PNoise(p*.16+43);
                turf=lerp(turf,turf*half3(.60,.68,.66),Tufts(p,drift)*.8);
                turf=lerp(turf,turf*half3(1.22,1.18,1.02),Tufts(p*1.31+17,1-drift)*.6);
                // Fallen petals and leaves take the local foliage colour.
                float2 lg=p*2.1,lc=floor(lg);float ls=PHash(lc+91);
                float2 lf=frac(lg)-.5-(float2(PHash(lc+3),PHash(lc+5))-.5)*.6;
                float leaf=(1-smoothstep(.055,.055+fwidth(lg.x)*1.2,length(lf*float2(1,1.7))))*step(.90,ls)*step(.5,drift);
                turf=lerp(turf,RegionLeaf(p,turf)*1.12,leaf*.9*saturate(1.2-fwidth(lg.x)*4));
                half3 pigment=turf;
                float slope=1-n.y,margin=0;
                if(_QuickValley>.5)
                {
                    // Relief is built like stacked card: each contour is one sheet, its lip catching ink.
                    float lift=h+(PNoise(p*.33)-.5)*1.1+(PNoise(p*1.3)-.5)*.22;
                    float sheet=lift/1.55,layer=floor(sheet),cut=frac(sheet);
                    float relief=smoothstep(.75,1.7,h);
                    float high=saturate((layer-1)/9);
                    half3 card=lerp(turf*half3(.96,.98,1.02),half3(.36,.43,.50),saturate(high*1.35));
                    card=lerp(card,half3(.74,.76,.75),smoothstep(.62,1,high));
                    card*=1+.07*(frac(layer*.5)>.25?1:-1);
                    float lip=1-smoothstep(.11,.125,cut);
                    float line0=1-smoothstep(fwidth(sheet)*.9,fwidth(sheet)*1.9,min(cut,1-cut));
                    card*=lerp(half3(1,1,1),half3(.74,.76,.86),lip);
                    card=lerp(card,half3(.13,.13,.19),line0*.72*saturate(1.4-fwidth(sheet)*5));
                    pigment=lerp(pigment,card,relief);
                    // Axe-cut strokes only on true rock faces.
                    float across=abs(n.x)>abs(n.z)?p.y:p.x;
                    float hatch=abs(frac(across*.62+PNoise(float2(across*.8,h*.7))*1.5)-.5)*2;
                    float stroke=(1-smoothstep(.05,.05+fwidth(across)*2.2,hatch))*step(.50,PNoise(float2(across*.5,h*.45)+9));
                    pigment=lerp(pigment,pigment*half3(.45,.46,.58),stroke*smoothstep(.34,.52,slope)*relief*.8);
                    // Shore: a bare sand sheet, then one wet line above the waterline.
                    float edge=h+(PNoise(p*.9)-.5)*.16;
                    float bank=smoothstep(.02,.06,slope)*(1-smoothstep(-.20,-.17,edge));
                    pigment=lerp(pigment,half3(.66,.57,.40),bank);
                    pigment=lerp(pigment,half3(.38,.32,.27),bank*(1-smoothstep(-.80,-.76,edge)));
                    // Beyond the board the sheet is left unprinted in three stepped washes.
                    float outside=max(max(-19-p.x,p.x-112),max(-24-p.y,p.y-96));
                    outside+= (PNoise(p*.07+3)-.5)*13;
                    float blank=smoothstep(0,.5,outside)*.38+smoothstep(7,7.5,outside)*.32+smoothstep(14,14.5,outside)*.30;
                    pigment=lerp(pigment,half3(.86,.79,.645),blank);margin=blank;
                }
                else
                {
                    half3 exposed=lerp(half3(.30,.36,.34),half3(.52,.55,.47),step(.5,PNoise(p*.7+h*.4)));
                    pigment=lerp(turf,exposed,smoothstep(.20,.24,slope+wob));
                }
                pigment=PrintPigment(pigment,PrintPlane(i.world,n));
                AmbientOcclusionFactor contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip));
                half3 lit=PrintLight(pigment,i.world,n,contact.indirectAmbientOcclusion,.12);
                // Bare paper takes only a trace of shade, so the margin frames the board without competing with it.
                lit=lerp(lit,pigment*lerp(.90,1.04,smoothstep(.30,.36,dot(n,GetMainLight().direction))),margin*.8);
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
            ENDHLSL
        }
    }
}
