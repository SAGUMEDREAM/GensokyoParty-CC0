// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace GP.Play01 {
public sealed partial class Play01Game {
private static readonly Vector2[] Map02Anchors={new Vector2(16,0),new Vector2(24,0),new Vector2(24,8),new Vector2(24,16),new Vector2(32,16),new Vector2(32,24),new Vector2(24,24),new Vector2(16,24),new Vector2(8,24),new Vector2(0,24),new Vector2(0,32),new Vector2(-8,32),new Vector2(-8,24),new Vector2(-16,24),new Vector2(-16,16),new Vector2(-16,8),new Vector2(-24,8),new Vector2(-24,0),new Vector2(-16,0),new Vector2(-16,-8),new Vector2(-8,-8),new Vector2(0,-8),new Vector2(0,0),new Vector2(8,0)};
private bool mapOverview=true,mapManual;
private Vector3 mapFocus=new Vector3(0,0,20);
private void ConfigureMap02(){
 if(paperV11){BuildPaperUi();Shadows02();UpdatePaperCamera(true);return;}
 BuildMap02Polish();
 cameraRig.transform.rotation=Quaternion.Euler(46,0,0);cameraRig.backgroundColor=new Color(.918f,.953f,.98f);cameraRig.orthographicSize=38;
 labelLayer.gameObject.SetActive(false);
 foreach(var panel in frame.GetComponentsInChildren<Image>()){if(panel.sprite==null)panel.color=panel.GetComponent<Button>()!=null?new Color(.57f,.22f,.24f):new Color(.94f,.93f,.86f,.97f);}

 foreach(string name in new[]{"Map Note","Map Legend","Journal Backing","Journal","Leader","Status"}){var t=frame.Find(name);if(t!=null)t.gameObject.SetActive(false);}
 for(int i=0;i<4;i++){seatPanels[i].rectTransform.anchoredPosition=new Vector2(24+i*310,24);seatPanels[i].rectTransform.sizeDelta=new Vector2(300,166);}
 var right=(RectTransform)frame.Find("Action Panel");right.anchoredPosition=new Vector2(1516,194);right.sizeDelta=new Vector2(380,510);portrait.gameObject.SetActive(false);dice.rectTransform.anchoredPosition=new Vector2(280,425);details.rectTransform.anchoredPosition=new Vector2(28,180);
 MakeButton(frame,"Overview","全景",1320,15,140,60,()=>{mapOverview=true;mapManual=false;});
 MakeButton(frame,"Follow","跟随",1320,82,140,60,()=>{mapOverview=false;mapManual=false;});PolishUi();World02();
}
public void SetMap02Overview(bool value){mapOverview=value;mapManual=false;}
private void LateUpdate(){if(!Map02||cameraRig==null)return;
 if(paperV11){UpdatePaperCamera(false);UpdatePaperPawns();UpdatePaperUi();return;}
 cameraRig.rect=new Rect(0,0,1,1);UpdateMap02Polish();UpdateWorld02();
 foreach(string id in new[]{"Overview","Follow"}){var control=frame.Find(id);if(control!=null)control.gameObject.SetActive(!OnMenu&&Match!=null&&Match.Phase!=GP.Session.MatchPhase.Result);}
 var mouse=Mouse.current;
 if(mouse!=null&&!OnMenu){if(mouse.middleButton.isPressed){mapManual=true;var d=mouse.delta.ReadValue();mapFocus+=new Vector3(-d.x,0,-d.y)*.035f;}if(Mathf.Abs(mouse.scroll.ReadValue().y)>0){mapManual=true;cameraRig.orthographicSize=Mathf.Clamp(cameraRig.orthographicSize-mouse.scroll.ReadValue().y*.02f,8,45);}}
 if(Keyboard.current!=null){if(Keyboard.current.fKey.wasPressedThisFrame){mapManual=false;mapOverview=false;}if(Keyboard.current.mKey.wasPressedThisFrame){mapManual=false;mapOverview=true;}}
 if(!mapManual){var target=mapOverview||Match==null?new Vector3(0,0,20):tokens[Match.ActiveSeat].position+new Vector3(2,0,1);mapFocus=Vector3.Lerp(mapFocus,target,1-Mathf.Exp(-Time.unscaledDeltaTime*5));float size=mapOverview||Match==null?38:Match.Phase==GP.Session.MatchPhase.Purchase||Match.Phase==GP.Session.MatchPhase.Upgrade?10:13;cameraRig.orthographicSize=Mathf.Lerp(cameraRig.orthographicSize,size,1-Mathf.Exp(-Time.unscaledDeltaTime*5));}
 cameraRig.transform.position=mapFocus+Vector3.right*(mapOverview?5:2)-cameraRig.transform.forward*90;
}
private GameObject Part(string name,PrimitiveType type,Vector3 p,Vector3 s,Color c)=>Primitive(name,type,p,s,c);
private GameObject Rock(string name,Vector3 p,Vector3 scale,Color color,int seed){
 var go=new GameObject(name);go.transform.SetParent(transform);go.transform.position=p;
 var mesh=new Mesh();var vertices=new Vector3[26];vertices[0]=new Vector3(0,scale.y,0);vertices[25]=Vector3.zero;
 for(int ring=0;ring<3;ring++)for(int i=0;i<8;i++){float a=i*Mathf.PI/4;float r=(ring==0?.35f:ring==1?.8f:1)*(1+.12f*Mathf.Sin(i*17+seed));vertices[1+ring*8+i]=new Vector3(Mathf.Cos(a)*scale.x*r,(.78f-ring*.36f)*scale.y,Mathf.Sin(a)*scale.z*r);}
 var tris=new System.Collections.Generic.List<int>();for(int i=0;i<8;i++){int j=(i+1)%8;tris.AddRange(new[]{0,1+j,1+i});for(int ring=0;ring<2;ring++){int a=1+ring*8+i,b=1+ring*8+j,c=a+8,d=b+8;tris.AddRange(new[]{a,b,c,b,d,c});}tris.AddRange(new[]{25,17+i,17+j});}
 // Separate faces retain painted faceted normals rather than an artificial cone silhouette.
 var vv=tris.Select(i=>vertices[i]).ToArray();mesh.vertices=vv;mesh.triangles=Enumerable.Range(0,vv.Length).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=Material(color);return go;
}
private void Tree(Vector3 p,int type,int seed){
 int start=transform.childCount;
 var bark=new Color(.30f,.23f,.19f);Part("Tree trunk",PrimitiveType.Cylinder,p+Vector3.up*1.6f,new Vector3(.34f,1.6f,.34f),bark);
 Color leaf=type==2?new Color(.94f,.63f,.75f):type==1?new Color(.19f,.39f,.31f):new Color(.35f,.56f,.30f);
 if(type==3){for(int i=0;i<5;i++){var q=p+new Vector3((i%3)*.4f,0,(i/3)*.5f);Part("Bamboo stem",PrimitiveType.Cylinder,q+Vector3.up*2,new Vector3(.12f,2,.12f),leaf);PaperCanopy("Bamboo leaves",q+Vector3.up*3,new Vector3(.9f,.28f,.7f),leaf,seed+i);}GroupParts(start,"Bamboo cluster",p);return;}
 for(int i=0;i<3;i++)PaperCanopy(type==2?"Cherry canopy":type==1?"Pine crown":"Broadleaf canopy",p+new Vector3((i-1)*.7f,2+i*.4f,0),new Vector3(type==1?1.1f:1.9f,type==1?1.3f:.65f,1.6f),leaf*(.94f+i*.04f),seed+i);
 GroupParts(start,type==2?"Cherry tree":type==1?"Pine tree":"Broadleaf tree",p);
}
private void Roof(Vector3 p,float w,float d,Color c){
 var go=new GameObject("Curved tiled roof");go.transform.SetParent(transform);go.transform.position=p;var v=new System.Collections.Generic.List<Vector3>();var t=new System.Collections.Generic.List<int>();
 for(int i=0;i<=8;i++){float x=(i/8f-.5f)*w;float y=1.6f*(1-Mathf.Abs(x)/(w*.5f));y+=.3f*Mathf.Pow(Mathf.Abs(x)/(w*.5f),6);v.Add(new Vector3(x,y,-d/2));v.Add(new Vector3(x,y,d/2));if(i>0){int a=(i-1)*2;t.AddRange(new[]{a,a+1,a+2,a+1,a+3,a+2});}}
 var m=new Mesh();m.vertices=v.ToArray();m.triangles=t.ToArray();m.RecalculateNormals();go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=Material(c);
 for(int i=0;i<=12;i++)Part("Roof tile seam",PrimitiveType.Cube,p+new Vector3(0,1.62f,(i/12f-.5f)*d),new Vector3(.16f,.13f,.1f),c*.8f);
}
private void House(Vector3 p,float w,float d,bool shrine){
 int start=transform.childCount;
 Color wood=shrine?new Color(.66f,.18f,.17f):new Color(.38f,.27f,.18f);Part("Stone foundation",PrimitiveType.Cube,p+Vector3.up*.2f,new Vector3(w+.5f,.4f,d+.5f),new Color(.57f,.59f,.55f));
 Part("Plaster wall",PrimitiveType.Cube,p+Vector3.up*1.7f,new Vector3(w,3,d),new Color(.91f,.89f,.77f));
 for(int i=0;i<4;i++){float x=(i/3f-.5f)*(w-.3f);Part("Timber pillar",PrimitiveType.Cube,p+new Vector3(x,1.8f,-d/2-.05f),new Vector3(.22f,3.2f,.25f),wood);}
 for(int i=0;i<3;i++){float x=(i-1)*w/3;Part(i==1?"Sliding door":"Lattice window",PrimitiveType.Cube,p+new Vector3(x,1.5f,-d/2-.13f),new Vector3(w/4,1.7f,.12f),new Color(.29f,.35f,.34f));for(int j=0;j<4;j++)Part("Window lattice",PrimitiveType.Cube,p+new Vector3(x+(j-1.5f)*w/18,1.5f,-d/2-.22f),new Vector3(.06f,1.7f,.08f),wood);}
 Roof(p+Vector3.up*3.2f,w+1.4f,d+1.2f,new Color(.23f,.31f,.36f));
 if(shrine){Roof(p+new Vector3(0,2.5f,-d/2),w*.6f,2,new Color(.28f,.35f,.39f));for(int i=0;i<3;i++)Part("Shrine steps",PrimitiveType.Cube,p+new Vector3(0,.15f+i*.12f,-d/2-1+i*.3f),new Vector3(w*.6f,.25f,1.6f-i*.3f),new Color(.64f,.65f,.60f));}
 GroupParts(start,shrine?"Shrine assembly":"Village house assembly",p);
}
private void GroupParts(int first,string name,Vector3 p){var parts=Enumerable.Range(first,transform.childCount-first).Select(i=>transform.GetChild(i)).ToArray();var root=new GameObject(name).transform;root.SetParent(transform);root.position=p;foreach(var part in parts)part.SetParent(root,true);}
private void BuildMap02Scenery(){
 Rock("Natural island earth",new Vector3(4,-6,14),new Vector3(49,6,43),new Color(.42f,.46f,.29f),80);Part("Grass terrain",PrimitiveType.Cylinder,new Vector3(4,-.5f,14),new Vector3(86,.4f,72),new Color(.48f,.65f,.37f));
 Part("Turquoise lake",PrimitiveType.Cylinder,new Vector3(10,-.02f,37),new Vector3(19,.04f,13),new Color(.22f,.64f,.67f));
 House(new Vector3(18,0,-8),8,6,true);House(new Vector3(30,0,-6),5,4,false);House(new Vector3(34,0,4),5,5,false);House(new Vector3(18,0,9),4,4,false);
 for(int side=-1;side<=1;side+=2)Part("Torii pillar",PrimitiveType.Cylinder,new Vector3(18+side*2,2.4f,-5),new Vector3(.4f,2.4f,.4f),new Color(.75f,.20f,.18f));
 Part("Torii lintel",PrimitiveType.Cube,new Vector3(18,4.5f,-5),new Vector3(5.5f,.4f,.55f),new Color(.28f,.22f,.21f));Part("Torii crossbar",PrimitiveType.Cube,new Vector3(18,3.6f,-5),new Vector3(4.8f,.25f,.3f),new Color(.75f,.20f,.18f));
 BuildPaintedHighlands();
 Part("Moriya terrace",PrimitiveType.Cylinder,new Vector3(-7,8,42),new Vector3(8,.35f,7),new Color(.48f,.57f,.42f));House(new Vector3(-7,8.4f,42),4,3,true);
 for(int i=0;i<4;i++){Part("Waterfall segment",PrimitiveType.Cube,new Vector3(2,1.4f+i*2.5f,36+i*.5f),new Vector3(1.7f,2.7f,.13f),new Color(.65f,.89f,.88f));Part("Waterfall foam",PrimitiveType.Sphere,new Vector3(2,.12f,35),new Vector3(3,.3f,2),new Color(.80f,.94f,.92f));}
 var random=new System.Random(184);for(int i=0;i<170;i++){var p=new Vector3((float)random.NextDouble()*68-30,0,(float)random.NextDouble()*54-10);if(p.z>33||p.x>27&&p.z<10||p.x>12&&p.x<24&&p.z<14)continue;bool clear=true;foreach(var e in board.Edges){var a=Point(e.FromNodeId);var b=Point(e.ToNodeId);var q=p-a;var ab=b-a;float u=Mathf.Clamp01(Vector3.Dot(q,ab)/ab.sqrMagnitude);if(Vector3.Distance(p,a+ab*u)<3.3f)clear=false;}if(clear)Tree(p,p.x<-12?3:i%9==0?2:i%3==0?1:0,i);}
 Part("Dirt patch",PrimitiveType.Cylinder,new Vector3(30,-.02f,-8),new Vector3(8,.03f,6),new Color(.62f,.53f,.38f));
 Part("Bridge deck",PrimitiveType.Cube,new Vector3(10,.1f,37),new Vector3(5,.25f,2.4f),new Color(.45f,.31f,.21f));for(int j=-1;j<=1;j+=2)Part("Bridge rail",PrimitiveType.Cube,new Vector3(10,1,37+j),new Vector3(5,.16f,.14f),new Color(.57f,.24f,.19f));
 for(int i=0;i<12;i++){var p=new Vector3(12+i*.65f,0,-11);Part("Fence post",PrimitiveType.Cube,p+Vector3.up*.65f,new Vector3(.14f,1.3f,.14f),new Color(.49f,.32f,.20f));Part("Fence rail",PrimitiveType.Cube,p+Vector3.up*.9f,new Vector3(.8f,.12f,.12f),new Color(.49f,.32f,.20f));}
 for(int i=0;i<2;i++){var p=new Vector3(14+i*8,0,-4);Part("Stone lantern base",PrimitiveType.Cylinder,p+Vector3.up*.6f,new Vector3(.45f,.6f,.45f),new Color(.62f,.65f,.59f));Part("Stone lantern light",PrimitiveType.Cube,p+Vector3.up*1.4f,new Vector3(.65f,.6f,.65f),new Color(.94f,.87f,.63f));Roof(p+Vector3.up*1.7f,1.1f,1.1f,new Color(.41f,.47f,.43f));}
 for(int i=0;i<35;i++){var p=new Vector3(8+i%9*.65f,0,-12+i/9*.7f);Rock("Shrub",p,new Vector3(.45f,.6f,.4f),new Color(.31f,.52f,.27f),i);Part("Flower",PrimitiveType.Sphere,p+Vector3.up*.65f,new Vector3(.18f,.12f,.18f),i%2==0?new Color(.96f,.77f,.85f):new Color(.95f,.94f,.74f));}
 Part("Shop awning",PrimitiveType.Cube,new Vector3(30,2.4f,-8.6f),new Vector3(5.4f,.16f,1.6f),new Color(.32f,.49f,.55f));Part("Shop counter",PrimitiveType.Cube,new Vector3(30,.6f,-9),new Vector3(3.8f,1.2f,.7f),new Color(.48f,.30f,.18f));for(int i=0;i<7;i++)Part("Produce basket",PrimitiveType.Sphere,new Vector3(28.5f+i*.5f,1.35f,-9),new Vector3(.38f,.3f,.4f),new Color(.73f,.52f,.24f));
 for(int i=0;i<16;i++){var p=new Vector3(8+i*.6f,0,-14);Part("Grass tuft",PrimitiveType.Cube,p+Vector3.up*.2f,new Vector3(.08f,.4f,.35f),new Color(.31f,.51f,.23f));}
 Rock("Cliff module",new Vector3(-22,0,44),new Vector3(3,5,2),new Color(.42f,.48f,.46f),91);
 Rock("Mountain foot",new Vector3(-23,0,40),new Vector3(4,2,3),new Color(.48f,.54f,.45f),92);
 Part("River bank",PrimitiveType.Cube,new Vector3(21,-.1f,38),new Vector3(2,.3f,6),new Color(.60f,.55f,.40f));
 for(int i=0;i<18;i++)Rock("Lake shore rock",new Vector3(10+Mathf.Cos(i)*10,0,37+Mathf.Sin(i)*7),new Vector3(1,.6f,1),new Color(.59f,.64f,.60f),i);
}
}}


