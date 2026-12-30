// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace GensokyoParty.Quick36
{
    /// <summary>Printed-paper interface kit shared by the public screen and the phones: flat pigment, cut edges, one ink line.</summary>
    static class FestivalPrint
    {
        public static readonly Color Navy=new Color32(52,64,92,255),Washi=new Color32(246,237,215,255),
            Gold=new Color32(240,214,150,255),Red=new Color32(180,62,46,255),Sumi=new Color32(46,41,56,255);
        static readonly Dictionary<string,Texture2D> sheets=new Dictionary<string,Texture2D>();
        static TMP_FontAsset serif,brush;

        public static void Style(UnityEngine.UI.Button b)
        {
            var colors=b.colors;
            colors.highlightedColor=new Color32(255,240,210,255);
            colors.selectedColor=new Color32(255,240,210,255);
            colors.pressedColor=new Color32(205,190,170,255);
            colors.disabledColor=new Color32(196,192,184,200);
            colors.fadeDuration=.05f;b.colors=colors;
        }
        public static TMP_FontAsset Serif(TMP_FontAsset fallback)=>Face(ref serif,"PrintSerif",fallback);
        public static TMP_FontAsset Brush(TMP_FontAsset fallback)=>Face(ref brush,"PrintBrush",fallback);
        static TMP_FontAsset Face(ref TMP_FontAsset slot,string file,TMP_FontAsset fallback)
        {
            if(slot)return slot;
            var source=Resources.Load<Font>("Paper11/"+file);
            if(!source)return fallback;
            slot=TMP_FontAsset.CreateFontAsset(source,72,7,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);
            slot.name=file;slot.fallbackFontAssetTable=new List<TMP_FontAsset>{fallback};
            return slot;
        }

        const int Size=192,Border=28,Span=Size-2*Border;
        /// <summary>Two texels per interface unit. Edges and fibre repeat across the tiled middle.</summary>
        public static Sprite Slice(string skin)
        {
            bool plain=skin=="StageFibre",seal=skin=="StageSeal";
            if(!sheets.TryGetValue(skin,out var sheet)||!sheet)sheets[skin]=sheet=Print(skin,plain,seal);
            return Sprite.Create(sheet,new Rect(0,0,Size,Size),new Vector2(.5f,.5f),200,0,SpriteMeshType.FullRect,
                plain||seal?Vector4.zero:Vector4.one*Border);
        }
        static Texture2D Print(string skin,bool plain,bool seal)
        {
            Color fill=skin=="StagePrimary"?Red:skin=="StageInk"?Navy:skin=="StageSilk"?new Color32(70,84,92,255):plain||seal?Color.white:Washi;
            bool dark=skin=="StagePrimary"||skin=="StageInk"||skin=="StageSilk";
            float lift=plain||seal?0:7,corner=seal?22:7;
            var pixels=new Color32[Size*Size];
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
                float fibre=Noise(x,y,5,34,3)*.6f+Noise(x,y,34,8,7)*.4f-.5f;
                float fleck=Noise(x,y,46,46,11);
                Color body=fill*(1+fibre*(dark?.13f:.075f));
                if(dark)body=Color.Lerp(body,Washi,Mathf.InverseLerp(.80f,.95f,fleck)*.30f);
                float cover=1,shade=0;
                if(!plain){
                    float d=Cut(x,y,lift,corner,seal?2.4f:1);
                    cover=Mathf.Clamp01(d+.5f);
                    if(seal)cover*=1-.55f*Mathf.InverseLerp(.80f,.93f,fleck);
                    else{
                        shade=Mathf.Clamp01(Cut(x-5,y+5,lift,corner,1)+.5f)*.34f;
                        float ink=Mathf.Clamp01(4.6f+Wave(x+y,5)*.5f-d);
                        if(dark)body=Color.Lerp(body,Washi,Mathf.Clamp01(1.7f-Mathf.Abs(d-11))*.72f);
                        body=Color.Lerp(body,Sumi,ink);
                    }
                }
                float alpha=cover+shade*(1-cover);
                Color mixed=alpha<.002f?Sumi:(body*cover+Sumi*(shade*(1-cover)))/alpha;
                mixed.a=alpha;pixels[y*Size+x]=mixed;
            }
            var sheet=new Texture2D(Size,Size,TextureFormat.RGBA32,false){name=skin,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            sheet.SetPixels32(pixels);sheet.Apply(false,true);return sheet;
        }
        static float Wave(float along,int seed)
        {
            float t=(along-Border)*Mathf.PI*2/Span;
            return Mathf.Sin(t+seed)*.62f+Mathf.Sin(t*2+seed*2.3f)*.30f;
        }
        static float Cut(float x,float y,float lift,float corner,float rough)
        {
            float left=x-1.5f-Wave(y,1)*rough,top=Size-1-y-1.5f-Wave(x,2)*rough;
            float right=Size-1-x-lift-1.5f-Wave(y,3)*rough,bottom=y-lift-1.5f-Wave(x,4)*rough;
            float h=Mathf.Min(left,right),v=Mathf.Min(top,bottom);
            return h<corner&&v<corner?corner-Mathf.Sqrt((corner-h)*(corner-h)+(corner-v)*(corner-v)):Mathf.Min(h,v);
        }
        static float Noise(float x,float y,int across,int down,int seed)
        {
            float u=(x-Border)*across/Span,v=(y-Border)*down/Span;
            int i=Mathf.FloorToInt(u),j=Mathf.FloorToInt(v);float f=u-i,g=v-j;f=f*f*(3-2*f);g=g*g*(3-2*g);
            float H(int a,int b){
                a=((a%across)+across)%across;b=((b%down)+down)%down;
                uint n=(uint)(a*374761393+b*668265263+seed*2147483);n=(n^(n>>13))*1274126177u;return ((n^(n>>16))&0xffff)/65535f;
            }
            return Mathf.Lerp(Mathf.Lerp(H(i,j),H(i+1,j),f),Mathf.Lerp(H(i,j+1),H(i+1,j+1),f),g);
        }
    }
}
