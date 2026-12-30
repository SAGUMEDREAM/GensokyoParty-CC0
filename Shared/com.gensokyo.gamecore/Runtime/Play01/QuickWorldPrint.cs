// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GP.Play01
{
    /// <summary>Woodblock presentation: district pigments, key-block line and card clouds. No rules live here.</summary>
    public sealed partial class QuickWorld
    {
        // Walking the ring crosses the seasons: spring shrine, summer village and lake, autumn manor and mountain, pale netherworld.
        private readonly struct Province
        {
            public readonly Vector2 Centre; public readonly float Reach; public readonly string Ground,Roof,Leaf;
            public Province(float x,float z,float reach,string ground,string roof,string leaf){Centre=new Vector2(x,z);Reach=reach;Ground=ground;Roof=roof;Leaf=leaf;}
        }
        private static readonly Province[] Provinces={
            new Province(4,7,15,"AFBE78","5B9585","93AC5C"),      // 博丽神社: moss, verdigris copper
            new Province(26,4,15,"D8CB9A","7F8D9C","A9B45E"),     // 人间之里: straw, grey tile
            new Province(47,-11,14,"76A088","7D5877","4B8674"),   // 魔法森林: deep teal, mulberry
            new Province(45,24,15,"B3CCA6","6A8C98","88AE74"),    // 雾之湖: reed green
            new Province(74,14,16,"DDB377","93353F","CF6038"),    // 红魔馆: autumn ochre, crimson
            new Province(80,48,19,"C2B77F","4B7393","DB9A45"),    // 妖怪之山: dry gold, slate blue
            new Province(52,61,14,"C6D383","817F5A","9ABB58"),    // 迷途竹林: bamboo yellow-green
            new Province(29,66,13,"B08D7B","5C4652","A56B53"),    // 旧地狱: ash and ember
            new Province(3,60,16,"CBC6D8","6C6293","A9A6C3"),     // 白玉楼: pale violet dusk
            new Province(6,30,14,"E2D6B2","488393","92AE70"),     // 命莲寺: raked sand, deep teal
        };
        private Texture2D regionGround,regionRoof,regionLeaf;
        private Material sumiLine;
        private SumiLinePass sumiPass;
        private Color fogBefore;
        private static readonly int InkStrength=Shader.PropertyToID("_InkStrength");

        private void PreparePrint()
        {
            fogBefore=RenderSettings.fogColor;
            Shader.SetGlobalFloat("_GP_RegionOn",tour?0:1);
            if(!tour){
                regionGround=BakeProvinces("District ground",p=>p.Ground);regionRoof=BakeProvinces("District roof",p=>p.Roof);regionLeaf=BakeProvinces("District foliage",p=>p.Leaf);
                Shader.SetGlobalTexture("_GP_RegionGround",regionGround);Shader.SetGlobalTexture("_GP_RegionRoof",regionRoof);Shader.SetGlobalTexture("_GP_RegionLeaf",regionLeaf);
                RenderSettings.fogColor=Tint("E6DFCB");cam.backgroundColor=Tint("E6DCC6");
            }
            var data=cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.antialiasing=Application.isMobilePlatform||Application.platform==RuntimePlatform.WebGLPlayer?AntialiasingMode.FastApproximateAntialiasing:AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=AntialiasingQuality.High;
            sun.shadowStrength=1;
            sumiLine=new Material(Resources.Load<Shader>("Paper11/SumiLine")){name="Sumi key block"};
            sumiPass=new SumiLinePass(sumiLine);
            RenderPipelineManager.beginCameraRendering+=InkCamera;
        }
        private static Texture2D BakeProvinces(string title,System.Func<Province,string> pick)
        {
            const int size=512;
            var pixels=new Color32[size*size];
            var pigments=new Color[Provinces.Length];
            for(int i=0;i<pigments.Length;i++)pigments[i]=Tint(pick(Provinces[i])).linear;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                var p=new Vector2(-40+(x+.5f)*160f/size,-40+(y+.5f)*160f/size);
                float total=0,nearest=float.MaxValue;var sum=Color.clear;
                foreach(var province in Provinces)nearest=Mathf.Min(nearest,(p-province.Centre).magnitude/province.Reach);
                for(int i=0;i<pigments.Length;i++){
                    float d=(p-Provinces[i].Centre).magnitude/Provinces[i].Reach;
                    float w=Mathf.Pow((nearest+.001f)/(d+.001f),130);total+=w;sum+=pigments[i]*w;
                }
                var mixed=(sum/total).gamma;mixed.a=1;pixels[y*size+x]=mixed;
            }
            var baked=new Texture2D(size,size,TextureFormat.RGBA32,false,false){name=title,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            baked.SetPixels32(pixels);baked.Apply(false,true);return baked;
        }
        private void InkCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!cam||sumiPass==null||camera!=cam&&camera.name!="Public phone camera")return;
            // Fine creases crowd small buildings from afar, so the key block prints lighter in panorama.
            sumiLine.SetFloat(InkStrength,Mathf.Lerp(.88f,.52f,Mathf.InverseLerp(13,42,camera.orthographicSize)));
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(sumiPass);
        }
        private void ReleasePrint()
        {
            RenderPipelineManager.beginCameraRendering-=InkCamera;
            RenderSettings.fogColor=fogBefore;Shader.SetGlobalFloat("_GP_RegionOn",0);
            foreach(var texture in new[]{regionGround,regionRoof,regionLeaf})if(texture)Destroy(texture);
            if(sumiLine)Destroy(sumiLine);
        }

        // Suyari-gasumi: the stepped cloud bands that frame a painted map, cut here from thick card.
        private void CardClouds()
        {
            var random=new System.Random(1814);
            float R()=>(float)random.NextDouble();
            var faces=new List<Vector3>();var faceT=new List<int>();
            var sides=new List<Vector3>();var sideT=new List<int>();
            var along=Quaternion.Euler(0,14,0)*Vector3.right;var across=Quaternion.Euler(0,14,0)*Vector3.forward;
            void Bar(Vector3 centre,float half,float radius)
            {
                const int arc=9;var rim=new List<Vector3>();
                for(int end=0;end<2;end++)for(int k=0;k<=arc;k++){
                    float a=Mathf.PI*(k/(float)arc-.5f)+(end==0?0:Mathf.PI);
                    rim.Add(centre+along*((end==0?half:-half)+Mathf.Cos(a)*radius)+across*(Mathf.Sin(a)*radius));
                }
                int first=faces.Count;faces.Add(centre);faces.AddRange(rim);
                for(int k=0;k<rim.Count;k++)faceT.AddRange(new[]{first,first+1+(k+1)%rim.Count,first+1+k});
                for(int k=0;k<rim.Count;k++){
                    var a=rim[k];var b=rim[(k+1)%rim.Count];int n=sides.Count;
                    sides.Add(a);sides.Add(b);sides.Add(b+Vector3.down*.34f);sides.Add(a+Vector3.down*.34f);
                    sideT.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                }
            }
            void Bank(float x,float z,float y,float reach,int bars)
            {
                for(int k=0;k<bars;k++){
                    // Bars overlap by a third so each bank reads as one stepped cloud.
                    var centre=new Vector3(x,y,z)+across*(k*2.5f)+along*((R()-.5f)*reach*.8f);
                    Bar(centre,reach*(.60f+.40f*R()),1.62f);
                }
            }
            foreach(var (x,z,y,reach,bars) in new[]{
                (-25f,-14f,5.5f,9f,4),(-31f,14f,6f,8f,4),(-29f,41f,7.5f,8f,4),(-27f,71f,9f,10f,5),
                (4f,-31f,5f,11f,3),(36f,-37f,5f,12f,3),(70f,-28f,6f,12f,4),(99f,-13f,7f,9f,4),(107f,13f,8f,8f,4),
                (8f,86f,11f,11f,4),(41f,90f,12f,12f,4)})Bank(x,z,y,reach,bars);
            Surface("Card cloud faces",faces,faceT,Ink("F6EEDC"));
            Surface("Card cloud edges",sides,sideT,Ink("D8B27C"));
        }

        private sealed class SumiLinePass : ScriptableRenderPass
        {
            private readonly Material material;
            private sealed class PassData { public Material Material; }
            public SumiLinePass(Material material)
            {
                this.material=material;renderPassEvent=RenderPassEvent.AfterRenderingOpaques;
                ConfigureInput(ScriptableRenderPassInput.Depth|ScriptableRenderPassInput.Normal);
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var resources=frame.Get<UniversalResourceData>();
                if(!material||!resources.cameraDepthTexture.IsValid()||!resources.cameraNormalsTexture.IsValid())return;
                using var builder=graph.AddRasterRenderPass<PassData>("Sumi key block",out var data);
                data.Material=material;
                builder.UseTexture(resources.cameraDepthTexture);builder.UseTexture(resources.cameraNormalsTexture);
                builder.SetRenderAttachment(resources.activeColorTexture,0);
                builder.SetRenderFunc(static (PassData pass,RasterGraphContext context)=>Blitter.BlitTexture(context.cmd,new Vector4(1,1,0,0),pass.Material,0));
            }
        }
    }
}
