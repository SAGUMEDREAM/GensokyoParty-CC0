// SPDX-License-Identifier: CC0-1.0
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private Transform die;
        private float rollStarted;
        private Quaternion dieRest;
        private Vector3 burstPoint,burstTarget;
        private float burstStarted;
        private int burstStyle, reactionSeat=-1;
        private sealed class PaperBurst
        {
            internal Transform root;
            internal readonly Transform[] pieces=new Transform[12];
            internal readonly LineRenderer[] rings=new LineRenderer[2];
            internal Vector3 origin,target;
            internal float started,duration,unit;
            internal int style;
            internal bool active;
        }
        private PaperBurst[] paperBursts;
        private int nextPaperBurst;
        private Mesh paperToken,coinToken,slashToken;
        private Material FeedbackInk(string hex)
        {
            string key="Feedback "+hex;
            if(materials.TryGetValue(key,out var existing))return existing;
            var material=new Material(art.UnlitMaterial){name=key,color=Tint(hex),enableInstancing=true};
            materials.Add(key,material);return material;
        }
        private static readonly Vector3[] Sides={Vector3.up,Vector3.back,Vector3.right,Vector3.left,Vector3.forward,Vector3.down};
        private void MistRibbons()
        {
            for(int band=0;band<2;band++)
            {
                var verts=new System.Collections.Generic.List<Vector3>();
                var triangles=new System.Collections.Generic.List<int>();
                var uv=new System.Collections.Generic.List<Vector2>();
                for(int j=0;j<=48;j++){
                    float u=j/48f, a=u*Mathf.PI*2+band;
                    float x=73+(8+band*2)*Mathf.Cos(a),z=16+(9+band)*Mathf.Sin(a);
                    float y=.8f+band*1.3f+.55f*Mathf.Sin(3*a);
                    verts.Add(new Vector3(x,y,z));verts.Add(new Vector3(x,y+2.5f,z));
                    uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,1));
                    int n=j*2;
                    if(j>0)triangles.AddRange(new[]{n-2,n-1,n,n,n-1,n+1});
                }
                var veil=Surface("Scarlet lake mist",verts,triangles,Painted("ScarletVeil"),uv);
                veil.transform.SetParent(crimson,true);
                veil.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        public void ShowDice(int raw)
        {
            if(raw<1||raw>6||cam==null)return;
            if(die==null)
            {
                die=Box("Washi die",0,0,0,1.38f,1.38f,1.38f,"F8E6BC").transform;
                // Each opposite pair sums to seven. Project this roll's physical face towards the camera at rest.
                for(int face=1;face<=6;face++)
                {
                    var normal=Sides[face-1];var orient=Quaternion.FromToRotation(Vector3.up,normal);
                    void Pip(float x,float z)
                    {
                        var pos=orient*new Vector3(x,.503f,z);
                        var pip=Solid("Inked pip",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,face==1?"B93F45":"484551").transform;
                        pip.SetParent(die,false);pip.localPosition=pos;pip.localRotation=orient;pip.localScale=new Vector3(face==1?.28f:.19f,.008f,face==1?.28f:.19f);
                    }
                    if((face&1)==1)Pip(0,0);
                    if(face>=2){Pip(-.24f,.24f);Pip(.24f,-.24f);}
                    if(face>=4){Pip(.24f,.24f);Pip(-.24f,-.24f);}
                    if(face==6){Pip(-.24f,0);Pip(.24f,0);}
                }
            }
            dieRest=Quaternion.FromToRotation(Sides[raw-1],(-cam.transform.forward+.08f*cam.transform.up).normalized);
            die.gameObject.SetActive(true);rollStarted=Time.unscaledTime;
            die.position=foot[active]+Vector3.up*4.75f;
        }
        public void Pulse(string cue,int seat,int node=-1)
        {
            if(cam==null||seat<0||seat>=foot.Length)return;
            EnsurePaperBursts();
            reactionSeat=seat;
            burstStyle=cue=="land"?13:cue=="buy"||cue=="license"?11:cue=="upgrade"?12:cue=="barrier"?8:cue=="demand"?9:cue=="mist"?10:cue=="travel"?7:cue=="rent"?2:cue=="sakuya"?3:cue=="youmu"?4:cue=="yukari"?5:cue=="reimu"?6:cue=="card"?1:0;
            bool estate=(burstStyle==11||burstStyle==12)&&node>=0&&estateAnchors.TryGetValue(node,out _);
            bool place=estate||burstStyle==7||burstStyle==13;
            burstPoint=estate?estateAnchors[node]+Vector3.up*2.1f:place?
                (node>=0&&node<nodes.Length?nodes[node]:foot[seat])+Vector3.up*(burstStyle==13?.18f:1.1f):actors[seat].bounds.center;
            burstStarted=Time.unscaledTime;
            var fx=paperBursts[nextPaperBurst];nextPaperBurst=(nextPaperBurst+1)%paperBursts.Length;
            fx.style=burstStyle;fx.origin=burstPoint;fx.target=burstPoint;fx.started=burstStarted;
            fx.duration=ReducedMotion?.38f:burstStyle==13?.32f:Fast?.42f:.82f;
            fx.unit=Mathf.Max(.85f,(PortraitPresentation?18:25)*MarkPixel);fx.active=true;fx.root.gameObject.SetActive(true);
            string accent=burstStyle==2||burstStyle==9?"B8423C":burstStyle==3||burstStyle==8?"57B6D1":burstStyle==4?"7DA950":burstStyle==5||burstStyle==10?"8A70B2":burstStyle==6?"B8423C":"D8AB55";
            for(int i=0;i<fx.pieces.Length;i++){
                var token=fx.pieces[i];
                token.GetComponent<MeshFilter>().sharedMesh=burstStyle==4?slashToken:burstStyle==2||burstStyle==9||burstStyle==11||burstStyle==12?coinToken:paperToken;
                token.GetComponent<Renderer>().sharedMaterial=FeedbackInk(i%3==0?"E8D8B5":accent);
                token.gameObject.SetActive(!ReducedMotion&&(burstStyle!=13||i<4));
            }
            foreach(var ring in fx.rings)ring.sharedMaterial=FeedbackInk(accent);
            if(burstStyle==13)reactionSeat=-1;
        }
        public void Challenge(int attacker,int responder)
        {
            Pulse("demand",attacker);burstTarget=actors[responder].bounds.center;
            if(paperBursts!=null)paperBursts[(nextPaperBurst+paperBursts.Length-1)%paperBursts.Length].target=burstTarget;
        }
        private Mesh EffectMesh(bool coin,bool slash)
        {
            var vertices=new System.Collections.Generic.List<Vector3>();
            var triangles=new System.Collections.Generic.List<int>();
            if(coin){
                for(int i=0;i<24;i++){
                    float angle=i*Mathf.PI/12;var p=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                    vertices.Add(p*.5f);vertices.Add(p*.23f);
                }
                for(int i=0;i<24;i++){int a=i*2,b=(i*2+2)%48;triangles.AddRange(new[]{a,b,a+1,b,b+1,a+1,a+1,b,a,a+1,b+1,b});}
            }else{
                vertices.AddRange(slash?new[]{new Vector3(-.12f,-.8f,0),new Vector3(.11f,-.5f,0),new Vector3(.12f,.8f,0),new Vector3(-.11f,.5f,0)}:
                    new[]{new Vector3(0,-.6f,0),new Vector3(.31f,0,0),new Vector3(0,.6f,0),new Vector3(-.31f,0,0)});
                triangles.AddRange(new[]{0,1,2,0,2,3,2,1,0,3,2,0});
            }
            var mesh=new Mesh{name=coin?"Paper coin with cutout":slash?"Tapered ink slash":"Cut paper spark"};
            var normals=new System.Collections.Generic.List<Vector3>(vertices.Count);for(int i=0;i<vertices.Count;i++)normals.Add(Vector3.back);
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetNormals(normals);mesh.RecalculateBounds();meshes.Add(mesh);return mesh;
        }
        private void EnsurePaperBursts()
        {
            if(paperBursts!=null)return;
            paperToken=EffectMesh(false,false);coinToken=EffectMesh(true,false);slashToken=EffectMesh(false,true);
            paperBursts=new PaperBurst[3];
            for(int s=0;s<paperBursts.Length;s++){
                var fx=paperBursts[s]=new PaperBurst();fx.root=new GameObject("Paper response pool "+s).transform;fx.root.SetParent(transform,false);
                for(int i=0;i<fx.pieces.Length;i++){
                    var token=new GameObject("Cut paper token",typeof(MeshFilter),typeof(MeshRenderer));token.transform.SetParent(fx.root,false);
                    var renderer=token.GetComponent<MeshRenderer>();renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                    fx.pieces[i]=token.transform;
                }
                for(int i=0;i<fx.rings.Length;i++){
                    var line=new GameObject("Calligraphic seal "+i,typeof(LineRenderer)).GetComponent<LineRenderer>();line.transform.SetParent(fx.root,false);
                    line.useWorldSpace=true;line.positionCount=49;line.numCornerVertices=2;line.numCapVertices=2;line.generateLightingData=true;
                    line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;fx.rings[i]=line;
                }
                fx.root.gameObject.SetActive(false);
            }
        }
        private void UpdatePaperBursts(float now)
        {
            if(paperBursts==null)return;
            foreach(var fx in paperBursts){
                if(!fx.active)continue;
                float t=Mathf.Clamp01((now-fx.started)/fx.duration);
                if(t>=1){fx.active=false;fx.root.gameObject.SetActive(false);continue;}
                float ease=1-Mathf.Pow(1-t,3),tail=1-Mathf.SmoothStep(.48f,1,t),u=fx.unit;
                var right=cam.transform.right;var up=cam.transform.up;
                for(int r=0;r<2;r++){
                    var ring=fx.rings[r];ring.enabled=fx.style!=13&&fx.style!=9;
                    float radius=u*(ReducedMotion?1.65f:fx.style==8?1.65f+ease*.25f:fx.style==5?1.1f+ease*.9f:.4f+ease*(r==0?2.1f:1.6f));
                    ring.widthMultiplier=u*(r==0?.14f:.065f)*(ReducedMotion?1:tail);
                    for(int n=0;n<=48;n++){
                        float angle=n*Mathf.PI/24+(ReducedMotion?0:fx.style==3?-t:t)*.5f;
                        float x=Mathf.Cos(angle)*radius,y=Mathf.Sin(angle)*radius;
                        // A double seal for barriers, an oval gap for Yukari, and a broken clock for Sakuya.
                        if(fx.style==5)y*=.44f;
                        if(fx.style==3&&r==1&&n%4==0){x*=.8f;y*=.8f;}
                        ring.SetPosition(n,fx.origin+up*(fx.style==8?u:0)+right*x+up*y-cam.transform.forward*.12f);
                    }
                }
                if(ReducedMotion)continue;
                for(int i=0;i<fx.pieces.Length;i++){
                    var piece=fx.pieces[i];if(!piece.gameObject.activeSelf)continue;
                    float angle=i*Mathf.PI/6,radial=(.35f+ease*2.6f)*u;
                    var offset=right*Mathf.Cos(angle)*radial+up*(Mathf.Sin(angle)*radial*.65f+t*u*1.5f);
                    if(fx.style==9){float p=Mathf.Clamp01(t*1.6f-i*.035f);offset=(fx.target-fx.origin)*p+up*Mathf.Sin(p*Mathf.PI)*u*2;}
                    else if(fx.style==3||fx.style==8||fx.style==5){angle+=t*(fx.style==3?-1:1);offset=right*Mathf.Cos(angle)*u*2+up*(1+Mathf.Sin(angle)*(fx.style==5?.5f:1.7f))*u;}
                    else if(fx.style==4)offset=right*((i%6-2.5f)*u*.38f+(i<6?1:-1)*ease*u*2)+up*((i%6-2.5f)*u*.45f+(i<6?.8f:-.4f)*u);
                    else if(fx.style==11||fx.style==12)offset=right*Mathf.Cos(angle)*u*(.4f+ease*1.7f)+up*(Mathf.Sin(t*Mathf.PI)*u*(2.5f+i%3*.4f)+i%3*u*.25f);
                    else if(fx.style==13)offset=right*Mathf.Cos(angle*3)*u*ease+up*(.25f+Mathf.Sin(t*Mathf.PI)*.4f)*u;
                    piece.position=fx.origin+offset-cam.transform.forward*.2f;
                    piece.rotation=Quaternion.LookRotation(cam.transform.forward,up)*Quaternion.Euler(0,0,fx.style==4?(i<6?-42:42):i*31+t*100);
                    float scale=u*(fx.style==4?1.35f:.62f)*(1-Mathf.SmoothStep(.4f,1,t));piece.localScale=Vector3.one*scale;
                }
            }
        }
        private static void SetFlagWidth(Transform flag,float fraction)
        {
            for(int part=1;part<5;part++){
                var strip=flag.GetChild(part);
                var size=strip.localScale;var center=strip.localPosition;
                size.x=(part==1?.78f:.085f)*fraction;
                center.x=(part==1?.39f:.19f+.18f*(part-2))*fraction;
                strip.localScale=size;strip.localPosition=center;
            }
        }
        private void UpdateFlagUnfurl(float now)
        {
            if(flags==null||flagOpenStarted==null)return;
            for(int i=0;i<flags.Length;i++){
                if(flagOpenStarted[i]<0||flags[i]==null)continue;
                var flag=flags[i];
                if(ReducedMotion){
                    SetFlagWidth(flag,1);
                    flagOpenStarted[i]=-1;continue;
                }
                float t=Mathf.Clamp01((now-flagOpenStarted[i])/.56f),ease=1-Mathf.Pow(1-t,3),width=Mathf.Lerp(.025f,1,ease);
                SetFlagWidth(flag,width);
                if(t>=1)flagOpenStarted[i]=-1;
            }
        }
        private void Update()
        {
            if(!cam)return;
            float now=Time.unscaledTime;
            UpdateFlagUnfurl(now);
            UpdateEstateArchitecture(now);
            UpdatePaperBursts(now);
            if(die!=null&&die.gameObject.activeSelf)
            {
                float u=(now-rollStarted)/(Fast?.32f:.88f);
                if(u>=1)die.gameObject.SetActive(false);
                else
                {
                    float spin=ReducedMotion?0:1-Mathf.SmoothStep(0,1,u/.69f);
                    die.rotation=dieRest*Quaternion.Euler(spin*315,spin*245,spin*70);
                    float lift=ReducedMotion?0:.95f*Mathf.Sin(Mathf.PI*Mathf.Min(1,u/.65f));
                    die.position=stageBoard
                        ?foot[active]+cam.transform.up*(Mathf.Max(5.95f,92*MarkPixel)+lift)-cam.transform.forward*4
                        :foot[active]+Vector3.up*(4.45f+lift)+cam.transform.right*1.18f;
                }
            }

        }
    }
}
