// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace GP.Play01 {
public sealed partial class Play01Game {
    private readonly List<(Transform Root,Vector3 Center,float Phase)> paintedLeaves=new List<(Transform,Vector3,float)>();
    private readonly Transform[] contactShadows=new Transform[4];
    private readonly float[] reactionUntil=new float[4];
    private TMP_Text feedback;
    private TMP_Text selectedAbility;
    private float feedbackUntil;
    private Material surfaceGrass,surfaceCliff,surfaceCedar,surfacePaper;
    private Material flowingWater;
    private Material Surface02(string key,Color tint,bool cutout=false){
        var m=cutout?new Material(Resources.Load<Shader>("Paper02/PaintedFoliage")):new Material(art.LitMaterial);m.name="Painted "+key;m.color=tint;m.mainTexture=Resources.Load<Texture2D>("Paper02/"+key);
        if(!cutout){m.SetFloat("_Smoothness",0);m.SetFloat("_Cull",0);}
        materials.Add(m);return m;
    }
    private void World02(){
        surfaceGrass=Surface02("Meadow",new Color(.86f,.96f,.86f));surfaceCliff=Surface02("Cliff",new Color(.9f,.96f,1));
        var landscapeShader=Resources.Load<Shader>("Paper02/PaintedLandscape");
        if(landscapeShader!=null){surfaceGrass=new Material(landscapeShader);surfaceGrass.SetTexture("_BaseMap",Resources.Load<Texture2D>("Paper02/Meadow"));surfaceGrass.SetTexture("_CliffMap",Resources.Load<Texture2D>("Paper02/Cliff"));materials.Add(surfaceGrass);}
        surfaceCedar=Surface02("Cedar",new Color(.9f,.86f,.82f));surfacePaper=Surface02("Washi",new Color(.95f,.98f,1));
        foreach(var name in new[]{"Natural island earth","Grass terrain"}){var go=transform.Find(name);if(go!=null)go.gameObject.SetActive(false);}
        // Extend land past the camera, with gently rolling outer country rather than a visible plinth.
        const int nx=112,nz=96;var vertices=new Vector3[(nx+1)*(nz+1)];var uv=new Vector2[vertices.Length];var triangles=new List<int>();
        for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++){
            float px=-86+x*176f/nx,pz=-66+z*176f/nz;
            float r=Mathf.Sqrt(Mathf.Pow((px-4)/46,2)+Mathf.Pow((pz-14)/42,2));
            float hills=Mathf.SmoothStep(0,1,(r-1)/.55f)*(Mathf.PerlinNoise(px*.027f+10,pz*.025f+20)*5-1.8f);
            int n=z*(nx+1)+x;vertices[n]=new Vector3(px,-.19f+hills,pz);uv[n]=new Vector2(px*.12f,pz*.12f);
            if(x<nx&&z<nz){int b=n+nx+1;triangles.AddRange(new[]{n,b,n+1,n+1,b,b+1});}
        }
        PaintedSurface("Continuous painted countryside",vertices,triangles.ToArray(),uv,surfaceGrass);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.89f,.94f,.96f);RenderSettings.fogStartDistance=115;RenderSettings.fogEndDistance=180;
        var mountain=transform.Find("Painted continuous mountain ridge").GetComponent<MeshFilter>();
        var ridge=mountain.mesh;var ridgePoints=ridge.vertices;
        for(int i=0;i<ridgePoints.Length;i++){var p=ridgePoints[i];float angle=Mathf.Atan2((p.z-45)/11,(p.x+7)/23);float outline=1+.065f*Mathf.Sin(angle*5)+.04f*Mathf.Cos(angle*3);float radius=Mathf.Sqrt(Mathf.Pow((p.x+7)/23,2)+Mathf.Pow((p.z-45)/11,2))/outline;p.y=HighlandHeight02(p.x,p.z,radius);ridgePoints[i]=p;}
        ridge.vertices=ridgePoints;ridge.RecalculateNormals();ridge.RecalculateBounds();
        mountain.GetComponent<Renderer>().sharedMaterials=new[]{surfaceGrass,surfaceGrass};
        foreach(var oldLedge in transform.Cast<Transform>().Where(t=>t.name=="Weathered foothill"))oldLedge.gameObject.SetActive(false);
        foreach(var filter in GetComponentsInChildren<MeshFilter>()){
            string name=filter.name;var renderer=filter.GetComponent<MeshRenderer>();if(renderer==null)continue;
            bool cliff=name.Contains("foothill")||name.Contains("escarpment")||name=="Lake shore rock"||name=="Cliff module";
            bool wood=name.Contains("Timber")||name.Contains("Fence")||name.Contains("barrel")||name.Contains("counter")||name.Contains("sign")||name.Contains("Offertory");
            if(cliff||wood||name=="Plaster wall"){
                var m=filter.mesh;m.uv=m.vertices.Select(v=>cliff?new Vector2(v.x*.23f+v.z*.13f,v.y*.22f):new Vector2(v.x*.3f+v.z*.3f,v.y*.3f)).ToArray();renderer.sharedMaterial=cliff?surfaceCliff:wood?surfaceCedar:surfacePaper;
            }
        }
        PaintedFoliage02();Water02();PaperUi02();Shadows02();
        feedback=Text(frame,"Action feedback","",460,865,850,70,30,TextAlignmentOptions.Center);feedback.color=new Color(.2f,.29f,.31f);
    }
    private float HighlandHeight02(float x,float z,float radius){
        float envelope=Mathf.Pow(Mathf.Max(0,1-radius*radius),.58f);
        float peak=4*Mathf.Exp(-(Mathf.Pow(x+17,2)+Mathf.Pow(z-50,2))/40)+3*Mathf.Exp(-(Mathf.Pow(x-1,2)+Mathf.Pow(z-49,2))/35);
        float h=envelope*(8+peak+2.5f*Mathf.PerlinNoise(x*.18f+3,z*.18f));
        float terrace=Vector2.Distance(new Vector2(x,z),new Vector2(-7,42));
        return Mathf.Lerp(7.9f,h,Mathf.SmoothStep(0,1,(terrace-2.5f)/3));
    }
    private void PaintedFoliage02(){
        string[] keys={"Broadleaf","Sakura","Bamboo","Hydrangea"};var mats=keys.Select(k=>Surface02(k,Color.white,true)).ToArray();
        var roots=transform.Cast<Transform>().Where(t=>t.name.EndsWith("tree")||t.name=="Bamboo cluster").ToArray();
        int index=0;
        foreach(var root in roots){
            if(!root.gameObject.activeSelf)continue;
            bool cherry=root.name=="Cherry tree",bamboo=root.name=="Bamboo cluster";int type=cherry?1:bamboo?2:0;
            foreach(var r in root.GetComponentsInChildren<Renderer>().Where(r=>r.name.Contains("canopy")||r.name.Contains("crown")||r.name.Contains("cluster")||r.name=="Bamboo leaves"))r.enabled=false;
            for(int j=0;j<(bamboo?2:3);j++){
                var p=root.position+new Vector3((j-1)*.65f,2.4f+j*.35f,.2f*j);var go=LeafCard02(p,bamboo?new Vector2(3.2f,2.3f):new Vector2(5.2f,3.8f),mats[type],index+j);
                go.transform.SetParent(root,true);
            }
            index++;
        }
        var rng=new System.Random(831);
        for(int i=0;i<125;i++){
            var p=new Vector3((float)rng.NextDouble()*132-62,0,(float)rng.NextDouble()*116-38);
            float r=Mathf.Sqrt(Mathf.Pow((p.x-4)/46,2)+Mathf.Pow((p.z-14)/42,2));
            if(r<1.03f||r>1.5f||p.z>36||!ClearDecor(p,4))continue;
            p.y=-.19f+Mathf.SmoothStep(0,1,(r-1)/.55f)*(Mathf.PerlinNoise(p.x*.027f+10,p.z*.025f+20)*5-1.8f);
            Part("Distant cedar trunk",PrimitiveType.Cylinder,p+Vector3.up*1.3f,new Vector3(.3f,1.3f,.3f),new Color(.42f,.3f,.21f));
            LeafCard02(p+Vector3.up*2.8f,new Vector2(4.5f,3.5f),mats[i%9==0?1:0],i);
        }
        for(int i=0;i<18;i++){var p=new Vector3(10+i*.65f,0,-12.8f+Mathf.Sin(i)*.5f);if(ClearDecor(p,2.5f))LeafCard02(p+Vector3.up*.5f,new Vector2(1.25f,.95f),mats[3],i);}
        for(int i=0;i<80;i++){
            float a=i*2.39996f,r=.72f+(i%7)*.035f,x=-7+Mathf.Cos(a)*23*r,z=45+Mathf.Sin(a)*11*r;
            float outline=1+.065f*Mathf.Sin(a*5)+.04f*Mathf.Cos(a*3),radius=r/outline;
            if(z<38||x>0&&x<5&&z<42||Vector2.Distance(new Vector2(x,z),new Vector2(-7,42))<5)continue;
            float y=HighlandHeight02(x,z,radius);var p=new Vector3(x,y,z);
            Part("Highland cedar trunk",PrimitiveType.Cylinder,p+Vector3.up*.8f,new Vector3(.18f,.8f,.18f),new Color(.39f,.29f,.21f));
            LeafCard02(p+Vector3.up*1.8f,new Vector2(3.2f,2.7f),mats[0],i);
        }
    }
    private GameObject LeafCard02(Vector3 p,Vector2 size,Material mat,int seed){
        var q=Quaternion.Euler(46,0,seed%3-1);var v=new[]{new Vector3(-size.x/2,-size.y/2,0),new Vector3(size.x/2,-size.y/2,0),new Vector3(-size.x/2,size.y/2,0),new Vector3(size.x/2,size.y/2,0)};
        var go=PaintedSurface("Painted leaf layer",v,new[]{0,2,1,1,2,3},new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one},mat);go.transform.position=p;go.transform.rotation=q;
        paintedLeaves.Add((go.transform,p,seed*.71f));return go;
    }
    private void Water02(){
        var fall=transform.Find("Continuous waterfall ribbon");
        if(fall!=null){
            var texture=new Texture2D(64,128,TextureFormat.RGBA32,false);var colors=new Color[64*128];
            for(int y=0;y<128;y++)for(int x=0;x<64;x++){float flow=Mathf.Pow(Mathf.Max(0,Mathf.Sin(x*.8f+Mathf.Sin(y*.08f)*.3f)),12);float streak=flow*(.4f+.4f*Mathf.Sin(y*.13f+x));colors[y*64+x]=Color.Lerp(new Color(.34f,.71f,.79f),new Color(.89f,.97f,.98f),Mathf.Clamp01(streak));}texture.SetPixels(colors);texture.Apply();texture.wrapMode=TextureWrapMode.Repeat;
            flowingWater=new Material(art.UnlitMaterial);flowingWater.mainTexture=texture;flowingWater.mainTextureScale=new Vector2(1,2);fall.GetComponent<Renderer>().sharedMaterial=flowingWater;materials.Add(flowingWater);
        }
        var lake=transform.Find("Turquoise lake");if(lake!=null)lake.gameObject.SetActive(false);
        var shore=new List<Vector3>();var pool=new List<Vector3>{new Vector3(10,.06f,37)};var shoreTriangles=new List<int>();var poolTriangles=new List<int>();
        for(int i=0;i<=96;i++){
            float a=i*Mathf.PI*2/96,r=1+.06f*Mathf.Sin(a*3)+.035f*Mathf.Cos(a*7);
            var delta=new Vector3(Mathf.Cos(a)*9.7f*r,0,Mathf.Sin(a)*6.5f*r);var center=new Vector3(10,.055f,37);
            shore.Add(center+delta*.98f);shore.Add(center+delta*1.07f);pool.Add(center+delta+Vector3.up*.005f);
            if(i<96){int n=i*2;shoreTriangles.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3});poolTriangles.AddRange(new[]{0,i+2,i+1});}
        }
        PaintedSurface("Painted shallow lake shore",shore.ToArray(),shoreTriangles.ToArray(),shore.Select(p=>new Vector2(p.x,p.z)).ToArray(),Material(new Color(.66f,.72f,.54f)));
        PaintedSurface("Clear organic lake",pool.ToArray(),poolTriangles.ToArray(),pool.Select(p=>new Vector2(p.x,p.z)).ToArray(),Material(new Color(.34f,.70f,.77f),true));
        foreach(string id in new[]{"Winding stream banks","Winding clear stream"}){
            var line=transform.Find(id).GetComponent<LineRenderer>();var original=new Vector3[line.positionCount];line.GetPositions(original);var smooth=new List<Vector3>();
            for(int k=0;k<original.Length-1;k++)for(int j=0;j<16;j++){
                float u=j/16f;var a=original[Mathf.Max(0,k-1)];var b=original[k];var c=original[k+1];var d=original[Mathf.Min(original.Length-1,k+2)];
                smooth.Add(.5f*((2*b)+(-a+c)*u+(2*a-5*b+4*c-d)*u*u+(-a+3*b-3*c+d)*u*u*u));
            }
            smooth.Add(original[original.Length-1]);line.positionCount=smooth.Count;line.SetPositions(smooth.ToArray());
            if(id.EndsWith("banks"))line.sharedMaterial=Material(new Color(.57f,.65f,.48f));
        }
        int shoreRock=0;foreach(var oldRock in transform.Cast<Transform>().Where(t=>t.name=="Lake shore rock"))if(shoreRock++%3!=0)oldRock.gameObject.SetActive(false);
        // Fine curved ripples have world-space movement, unlike rigid vertical screen-facing strips.
        for(int i=0;i<20;i++){
            float x=4+i%6*2.1f,z=34+i/6*1.7f;var points=Enumerable.Range(0,12).Select(j=>new Vector3(x+j*.18f,.085f,z+Mathf.Sin(j*.3f)*.08f)).ToArray();
            Strip("Lake painted ripple",points,.035f,new Color(.72f,.88f,.88f));
        }
    }
    private void PaperUi02(){
        var paper=Resources.Load<Texture2D>("Paper02/Washi");if(paper==null)return;var sprite=Sprite.Create(paper,new Rect(0,0,paper.width,paper.height),new Vector2(.5f,.5f),100);
        foreach(var image in frame.GetComponentsInChildren<Image>(true))if(image.sprite==null&&image.GetComponent<Button>()==null){image.sprite=sprite;image.color=new Color(.98f,.99f,1,.96f);}
        var right=(RectTransform)frame.Find("Action Panel");right.anchoredPosition=new Vector2(1516,208);right.sizeDelta=new Vector2(380,500);
        details.rectTransform.anchoredPosition=new Vector2(28,190);details.rectTransform.sizeDelta=new Vector2(324,220);
        details.enableAutoSizing=true;details.fontSizeMin=19;details.fontSizeMax=24;
        selectedAbility=Text(menu.transform.Find("Surface"),"Selected ability","",75,80,1000,28,19);
        labelLayer.gameObject.SetActive(true);
        foreach(var label in regionLabels)if(label.Rect!=null)label.Rect.gameObject.SetActive(false);
        for(int i=0;i<24;i++){badges[i].sizeDelta=new Vector2(84,38);badgeTexts[i].rectTransform.sizeDelta=new Vector2(84,38);badgeTexts[i].fontSize=18;}
    }
    private void Shadows02(){
        var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);var pixels=new Color[4096];
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){float r=Mathf.Sqrt(Mathf.Pow((x-31.5f)/31,2)+Mathf.Pow((y-31.5f)/31,2));pixels[y*64+x]=new Color(.15f,.23f,.2f,Mathf.Pow(Mathf.Clamp01(1-r),2)*.45f);}tex.SetPixels(pixels);tex.Apply();
        var mat=new Material(art.TokenMaterial);mat.mainTexture=tex;materials.Add(mat);
        for(int i=0;i<4;i++){
            var go=PaintedSurface("Character contact shadow "+i,new[]{new Vector3(-.7f,0,-.5f),new Vector3(.7f,0,-.5f),new Vector3(-.7f,0,.5f),new Vector3(.7f,0,.5f)},new[]{0,2,1,1,2,3},new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one},mat);contactShadows[i]=go.transform;
        }
    }
    private void UpdateWorld02(){
        float t=Time.unscaledTime;
        var active=Match!=null&&!OnMenu?tokens[Match.ActiveSeat].position+Vector3.up*.75f:Vector3.zero;
        Shader.SetGlobalVector("_GPActivePawn",new Vector4(active.x,active.y,active.z,Match!=null&&!OnMenu?1:0));
        if(flowingWater!=null)flowingWater.mainTextureOffset=new Vector2(0,-t*.65f);
        foreach(var leaf in paintedLeaves)leaf.Root.localRotation=Quaternion.Euler(46,0,Mathf.Sin(t*.8f+leaf.Phase)*1.2f);
        for(int i=0;i<4;i++){
            contactShadows[i].gameObject.SetActive(tokens[i].gameObject.activeSelf&&!OnMenu);var p=tokens[i].position;contactShadows[i].position=new Vector3(p.x,.045f,p.z);
            var sprite=tokens[i].GetComponent<SpriteRenderer>();if(sprite.sprite==null)continue;float scale=1.75f/sprite.sprite.bounds.size.y;
            float bounce=Mathf.Sin(t*2.4f+i)*.014f;float reaction=t<reactionUntil[i]?Mathf.Sin((reactionUntil[i]-t)*18)*.08f:0;
            tokens[i].localScale=new Vector3(scale*(1-bounce+reaction),scale*(1+bounce-reaction),scale);
            if(moving!=null&&moving.Seat==i){sprite.flipX=moveStart.x>Point(moving.Node).x;tokens[i].localScale=new Vector3(scale*.95f,scale*1.05f,scale);}
        }
        if(feedback!=null)feedback.gameObject.SetActive(!OnMenu&&t<feedbackUntil);
    }
    private void Feedback02(MatchEvent e){
        if(!Map02||feedback==null)return;
        string text=e.Kind==MatchEventKind.Purchased?"经营权入手 · −"+e.Amount:e.Kind==MatchEventKind.Upgraded?"升级完成 · −"+e.Amount:e.Kind==MatchEventKind.RentPaid?"支付通行费 · −"+e.Amount:e.Kind==MatchEventKind.SkillUsed?"二刀流 · 节省 "+e.Amount:"";
        if(text.Length==0)return;
        if(e.Kind==MatchEventKind.RentPaid&&Time.unscaledTime<feedbackUntil&&feedback.text.StartsWith("二刀流"))return;
        feedback.text=text;feedbackUntil=Time.unscaledTime+1.8f;reactionUntil[e.Seat]=Time.unscaledTime+.65f;
        if(e.Kind==MatchEventKind.SkillUsed){
            PlaySound("upgrade");var ps=Motes("Two sword paper sparks",tokens[e.Seat].position+Vector3.up*.8f,new Color(.62f,.85f,.78f),0,.14f,new Vector3(0,1,0));ps.Emit(24);Destroy(ps.gameObject,2.5f);
            for(int i=0;i<2;i++){var p=tokens[e.Seat].position+Vector3.up;var offset=cameraRig.transform.right*1.2f+cameraRig.transform.up*(i==0?1:-1);int before=transform.childCount;Strip("Two sword paper slash",new[]{p-offset,p+offset},.12f,new Color(.78f,.96f,.91f));Destroy(transform.GetChild(before).gameObject,.45f);}
        }
    }
}}
