// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Domain;
using GP.Session;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static GP.Play01.Play01Text;

namespace GP.Play01
{
    public sealed partial class Play01Game
    {
        private readonly Transform[] pawnArt=new Transform[4];
        private readonly TMPro.TMP_Text[] ownerStamps=new TMPro.TMP_Text[24];
        private readonly Dictionary<string,LineRenderer> paperRoutes=new Dictionary<string,LineRenderer>();
        private Material paperTrail, paperShortcut, paperRouteActive, paperShortcutActive;
        private const float PawnHeight=3.75f;
        private bool paperV11, diceShown;
        private float paperCameraDistance;
        private Bounds[] paperLandmarkBounds;

        private bool PaperLandmarkInFront(Vector3 tile)
        {
            var toward=cameraRig.transform.forward;
            var ray=new Ray(tile-toward*30+Vector3.up*.24f,toward);
            foreach(var bounds in paperLandmarkBounds)
                if(bounds.IntersectRay(ray,out float distance)&&distance<29.7f)return true;
            return false;
        }

        private void UpdatePaperCamera(bool snap)
        {
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            var mouse=UnityEngine.InputSystem.Mouse.current;
            if(!snap&&keyboard!=null&&!OnMenu)
            {
                if(keyboard.fKey.wasPressedThisFrame)SetMap02Overview(false);
                if(keyboard.mKey.wasPressedThisFrame)SetMap02Overview(true);
            }
            if(!snap&&mouse!=null&&!OnMenu)
            {
                if(mouse.middleButton.isPressed)
                {
                    mapManual=true;
                    var d=mouse.delta.ReadValue();
                    var right=cameraRig.transform.right;
                    var forward=Vector3.Cross(right,Vector3.up);
                    float unitsPerPixel=2*cameraRig.orthographicSize/Mathf.Max(1,Screen.height);
                    mapFocus-=(right*d.x+forward*d.y*1.55f)*unitsPerPixel;
                    mapFocus=new Vector3(Mathf.Clamp(mapFocus.x,-56,62),mapFocus.y,Mathf.Clamp(mapFocus.z,-36,73));
                }
                float scroll=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(scroll)>0)
                {
                    mapManual=true;
                    cameraRig.orthographicSize=Mathf.Clamp(cameraRig.orthographicSize-scroll*.021f,8,37);
                }
            }

            bool scenic=OnMenu;
            bool overview=mapOverview&&!scenic;
            bool decision=Match!=null&&!IsAnimating&&Match.ActiveSeat==Match.HumanSeat&&DecisionPhase(Match.Phase);
            float t=snap?1:1-Mathf.Exp(-Time.unscaledDeltaTime*7);
            if(!mapManual||snap)
            {
                var rotation=Quaternion.Euler(overview?51:decision?30:33,overview?18:27,0);
                var ahead=rotation*Vector3.forward;
                ahead.y=0;
                ahead.Normalize();
                Vector3 pawn=Match==null?Point("00"):tokens[Match.ActiveSeat].position;
                Vector3 target=scenic?new Vector3(6.0f,2.25f,10.5f):overview?new Vector3(4,2.7f,18.2f):
                    new Vector3(pawn.x,1.20f,pawn.z)+ahead*(decision?3.2f:2.85f)+rotation*Vector3.right*(decision?3.8f:.75f);
                float size=scenic?18.2f:overview?37.7f:decision?11.75f:12.65f;
                cameraRig.transform.rotation=Quaternion.Slerp(cameraRig.transform.rotation,rotation,t);
                mapFocus=Vector3.Lerp(mapFocus,target,t);
                cameraRig.orthographicSize=Mathf.Lerp(cameraRig.orthographicSize,size,t);
                paperCameraDistance=Mathf.Lerp(paperCameraDistance,overview?65:scenic?38:30,t);
            }
            cameraRig.rect=new Rect(0,0,1,1);
            cameraRig.backgroundColor=new Color32(189,219,236,255);
            cameraRig.nearClipPlane=.25f;
            cameraRig.farClipPlane=200;
            cameraRig.transform.position=mapFocus-cameraRig.transform.forward*paperCameraDistance;
        }

        private void UpdatePaperPawns()
        {
            float time=Time.unscaledTime;
            int actor=Match==null?-1:Match.ActiveSeat;
            for(int i=0;i<4;i++)
            {
                var token=tokens[i];
                var visual=pawnArt[i];
                var sprite=visual.GetComponent<SpriteRenderer>();
                bool visible=token.gameObject.activeSelf&&!OnMenu;
                contactShadows[i].gameObject.SetActive(visible);
                if(!visible||sprite.sprite==null)continue;
                bool clustered=i!=actor&&(tokens[actor].position-token.position).sqrMagnitude<.48f;
                var right=cameraRig.transform.right;
                var forward=Vector3.Cross(right,Vector3.up);
                visual.localPosition=clustered?right*((i-1.65f)*.65f)+forward*(.55f+i*.26f):Vector3.zero;
                visual.rotation=Quaternion.Euler(16,cameraRig.transform.eulerAngles.y,0);
                var p=visual.position;
                contactShadows[i].position=new Vector3(p.x,.225f,p.z);
                var foot=token.position;
                if(i==actor)
                {
                    if(paperFocusHalo==null)
                    {
                        paperFocusHalo=MakeFocusHalo();
                    }
                    paperFocusHalo.position=new Vector3(foot.x,.231f,foot.z);
                }
                float width=1;
                if(moving!=null&&moving.Seat==i)
                {
                    float step=Vector3.Dot(Point(moving.Node)-moveStart,right);
                    if(Mathf.Abs(step)>.20f)sprite.flipX=step<0;
                    width=1-.33f*Mathf.Sin(progress*Mathf.PI);
                }
                float height=PawnHeight*(clustered?.52f:1);
                float size=height/sprite.sprite.bounds.size.y;
                float wobble=Mathf.Sin(time*2.4f+i)*.012f+(time<reactionUntil[i]?Mathf.Sin((reactionUntil[i]-time)*18)*.065f:0);
                visual.localScale=new Vector3(size*width*(1-wobble),size*(1+wobble),size);
                sprite.sortingOrder=i==actor?3:1;
            }
            if(paperFocusHalo!=null)paperFocusHalo.gameObject.SetActive(Match!=null&&!OnMenu&&!IsAnimating&&Match.Phase!=MatchPhase.Result);
            feedback.gameObject.SetActive(!OnMenu&&Match.Phase!=MatchPhase.Result&&time<feedbackUntil);
        }

        private Transform paperFocusHalo;

        private Transform MakeFocusHalo()
        {
            const int count=48;
            var v=new Vector3[(count+1)*2];
            var t=new int[count*6];
            for(int i=0;i<=count;i++)
            {
                float a=i*2*Mathf.PI/count;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int n=i*2;
                v[n]=radial*1.57f;
                v[n+1]=radial*1.74f;
                if(i==count)break;
                int k=i*6;
                t[k]=n;t[k+1]=n+2;t[k+2]=n+1;t[k+3]=n+1;t[k+4]=n+2;t[k+5]=n+3;
            }
            return PaintedSurface("Current traveler's gilt paper ring",v,t,new Vector2[v.Length],
                Material(new Color32(255,231,145,255),true)).transform;
        }

        public static Vector2 Map02Anchor(string node)=>Map02Anchors[int.Parse(node)];

        private void BuildPaperWorld()
        {
            paperLandmarkBounds=transform.Find("Paper Craft District").GetComponentsInChildren<MeshRenderer>()
                .Where(r=>r.name!="RiverBridge").Select(r=>r.bounds).ToArray();
            var sun=transform.Find("Neutral Daylight 6500K").GetComponent<Light>();
            sun.transform.rotation=Quaternion.Euler(38,-36,0);
            sun.intensity=1.11f;
            sun.shadowStrength=.70f;
            sun.shadowNormalBias=.33f;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.62f,.69f,.77f);
            RenderSettings.ambientEquatorColor=new Color(.60f,.63f,.60f);
            RenderSettings.ambientGroundColor=new Color(.43f,.46f,.34f);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogColor=new Color(.74f,.86f,.93f);
            RenderSettings.fogStartDistance=63;
            RenderSettings.fogEndDistance=140;

            var terrain=new Material(Resources.Load<Shader>("Paper11/PigmentLandscape"));
            var water=new Material(Resources.Load<Shader>("Paper11/MovingWater"));
            materials.Add(terrain);
            materials.Add(water);
            const int cells=148;
            var vertices=new Vector3[(cells+1)*(cells+1)];
            var uv=new Vector2[vertices.Length];
            var triangles=new List<int>(cells*cells*6);
            for(int z=0;z<=cells;z++)
            for(int x=0;x<=cells;x++)
            {
                float px=-93+x*1.39f,pz=-62+z*1.29f;
                int n=z*(cells+1)+x;
                vertices[n]=new Vector3(px,LandHeight(px,pz),pz);
                uv[n]=new Vector2(px*.17f,pz*.17f);
                if(x<cells&&z<cells)
                {
                    int b=n+cells+1;
                    triangles.AddRange(new[]{n,b,n+1,n+1,b,b+1});
                }
            }
            var landscape=PaintedSurface("Continental valley, ridgelines and Moriya shelf",vertices,triangles.ToArray(),uv,terrain);
            landscape.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;

            var creek=Enumerable.Range(0,100).Select(i=>{
                float z=-38+i*.585f;
                float x=20+.41f*Mathf.Sin(z*.48f)+.83f*Mathf.Sin(z*.12f);
                // Depart east above the village before joining the lake's northern bank.
                x+=Mathf.SmoothStep(0,1,(z-8)/6)*.42f;
                return new Vector3(x,-.081f,z);
            }).ToArray();
            Basin("Mill pond",creek[creek.Length-1]+Vector3.up*.006f,1.62f,1.36f,water);
            var creekBank=creek.Select(p=>p+Vector3.down*.012f).ToArray();
            WaterRibbon("Silt bank along the village mill race",creekBank,1.60f,Material(new Color32(174,155,111,255)));
            WaterRibbon("Mill race and shallow water",creek,1.30f,water);
            var falls=Enumerable.Range(0,30).Select(i=>{
                float z=34.03f+i*.342f,x=-.36f+Mathf.Sin(i*.15f)*.57f;
                return new Vector3(x,LandHeight(x,z)+.34f,z);
            }).Reverse().ToArray();
            WaterRibbon("Moriya falls",falls,1.23f,water);
            Motes("Foam where the falls meet the headstream",new Vector3(0,.16f,34.16f),
                new Color(.78f,.94f,.97f,.66f),9,.15f,new Vector3(.39f,.57f,0));
            WaterRibbon("Shallow run under the falls",new[]{
                new Vector3(-.1f,-.065f,34.29f),new Vector3(2,-.066f,34.3f),new Vector3(5,-.068f,35.4f),new Vector3(11,-.069f,36f)
            },1.9f,water);
            Basin("Misty Lake",new Vector3(13.8f,-.055f,39.12f),11.05f,4.35f,water);

            var stone=new Color32(184,174,148,255);
            var soil=new Color32(139,107,66,255);
            for(int i=0;i<6;i++)
            for(int j=0;j<3;j++)
            {
                float x=14.2f+j*1.02f+(i%2)*.15f,z=2.12f+i*.67f;
                var paving=Part("Hakurei approach slab",PrimitiveType.Cube,new Vector3(x,-.025f+i*.030f,z),
                    new Vector3(.97f,.16f,.62f),Color.Lerp(stone,Color.white,(i+j)%4*.044f));
                paving.transform.rotation=Quaternion.Euler(0,(j-1)*2,0);
            }
            for(int i=0;i<8;i++)
            for(int j=0;j<5;j++)
            {
                float x=26.35f+j*.68f+(i%2)*.12f,z=-.82f+i*.60f;
                Part("Market court flatstone",PrimitiveType.Cube,new Vector3(x,-.118f,z),
                    new Vector3(.63f,.14f,.55f),Color.Lerp(stone,Color.white,(i*3+j)%5*.035f));
            }
            for(int i=0;i<8;i++)
            {
                var position=new Vector3(11.1f+Mathf.Sin(i*.85f)*.38f,-.20f,4.5f+i*.64f);
                Rock("Stone bed edging below the shrine",position,new Vector3(.44f,.30f+.16f*(i%3),.45f),stone,i+99);
                var shrub=position-Vector3.right*.66f;
                if(i%2==0)
                    Rock("Low folded azalea hedge",shrub,new Vector3(.68f,.65f,.66f),
                        i%4==0?new Color32(93,147,90,255):new Color32(128,159,92,255),i+129);
            }
            for(int row=0;row<5;row++)
            {
                float x=29.2f+row*.75f;
                Part("Raised vegetable bed",PrimitiveType.Cube,new Vector3(x,-.025f,-6.26f-row*.08f),
                    new Vector3(.57f,.29f,4.10f),soil);
                for(int j=0;j<8;j++)
                    Rock("Folded vegetable rosette",new Vector3(x,.13f,-8.06f+j*.50f-row*.08f),
                        new Vector3(.23f,.33f,.23f),row%2==0?new Color32(101,154,63,255):new Color32(124,168,77,255),j+row*31);
            }
            var rng=new System.Random(9916);
            for(int i=0;i<35;i++)
            {
                float z=-13+i*.79f;
                float side=i%2==0?-1:1;
                float x=20+.41f*Mathf.Sin(z*.48f)+.83f*Mathf.Sin(z*.12f)+Mathf.SmoothStep(0,1,(z-8)/6)*.42f+side*(1.38f+(float)rng.NextDouble()*.32f);
                var p=new Vector3(x,-.14f,z);
                if(i%6!=1&&ClearDecor(p,2.3f))
                    Rock("Slate river bank cut",p,new Vector3(.28f+(float)rng.NextDouble()*.38f,.24f+(float)rng.NextDouble()*.35f,.33f),stone,i);
            }
            for(int i=0;i<15;i++)
            {
                float x=-23+i*1.88f,z=35.7f+1.0f*Mathf.Sin(i*.87f);
                Rock("Folded granite foothill",new Vector3(x,LandHeight(x,z)-.35f,z),new Vector3(1.53f,1.5f+(i%4)*.31f,1.17f),
                    Color.Lerp(stone,new Color32(111,124,119,255),.3f+i%3*.18f),700+i);
            }
            AddMeadowFlowers();

            // Legacy regional assets provide coverage for the districts still being remodeled.
            string[] ids={"bamboo-forest","old-hell","netherworld","myouren-temple","magic-forest","human-village"};
            Vector3[] centers={new Vector3(-25,0,16),new Vector3(-27,0,-5),new Vector3(-16,0,-14),
                new Vector3(-8,0,5.5f),new Vector3(8,0,16),new Vector3(5.8f,0,-12)};
            for(int i=0;i<ids.Length;i++)Spawn(ids[i],centers[i],Vector3.one*1.68f).name="Regional landmark "+ids[i];
        }

        private static float LandHeight(float x,float z)
        {
            float Hill(float cx,float cz,float w,float d,float h)
            {
                float r=new Vector2((x-cx)/w,(z-cz)/d).magnitude;
                return h*Mathf.Pow(Mathf.Clamp01(1-r),1.12f);
            }
            float shelf=Mathf.Min(8,Hill(-7,45,24,13,15.7f));
            float peaks=Hill(-19,52,24,19,22)+Hill(5,54,22,21,18)+Hill(-34,60,34,23,15);
            float interference=(Mathf.PerlinNoise(x*.22f+13,z*.185f+32)-.5f)*2.85f;
            float highland=Mathf.Max(shelf,peaks)+interference;
            float platform=Vector2.Distance(new Vector2(x,z),new Vector2(-7,42.2f));
            highland=Mathf.Lerp(7.92f,highland,Mathf.SmoothStep(0,1,(platform-3.3f)/4f));
            float north=Mathf.SmoothStep(0,1,(z-33.55f)/6.5f)*Mathf.Max(0,highland);
            float outer=Mathf.SmoothStep(0,1,(Mathf.Abs(x-2)-41)/13);
            float far=outer*(Hill(-55,13,32,37,8)+Hill(53,24,27,39,9)+Mathf.PerlinNoise(x*.062f+7,z*.07f+10)*2);
            float land=-.19f+north+far;
            float lake=new Vector2((x-13.8f)/11.05f,(z-39.12f)/4.35f).magnitude;
            float shore=Mathf.SmoothStep(0,1,(lake-1.085f)/.23f);
            land=Mathf.Lerp(-.23f,land,shore);
            float channel=Mathf.Abs(z-(34.24f+.16f*x));
            float channelBank=Mathf.SmoothStep(0,1,(channel-1.70f)/1.50f);
            float channelLimits=Mathf.Max(Mathf.SmoothStep(0,1,-x-.39f),Mathf.SmoothStep(0,1,(x-10.8f)/3.8f));
            return Mathf.Lerp(-.23f,land,Mathf.Max(channelBank,channelLimits));
        }

        private void WaterRibbon(string name,Vector3[] points,float halfWidth,Material material)
        {
            var v=new Vector3[points.Length*2];
            var uv=new Vector2[v.Length];
            var tris=new List<int>();
            float distance=0;
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];
                var along=points[Mathf.Min(points.Length-1,i+1)]-points[Mathf.Max(0,i-1)];
                var normal=new Vector3(-along.z,0,along.x).normalized;
                if(i>0)distance+=Vector3.Distance(points[i-1],p);
                float w=halfWidth*(.9f+.1f*Mathf.Cos(i*.43f));
                int n=i*2;
                v[n]=p-normal*w;
                v[n+1]=p+normal*w;
                uv[n]=new Vector2(0,distance);
                uv[n+1]=new Vector2(1,distance);
                if(i>0)tris.AddRange(new[]{n-2,n-1,n,n-1,n+1,n});
            }
            var renderer=PaintedSurface(name,v,tris.ToArray(),uv,material).GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        private void Basin(string name,Vector3 p,float w,float d,Material mat)
        {
            var vertices=new List<Vector3>{p};
            var uv=new List<Vector2>{new Vector2(.5f,0)};
            var triangles=new List<int>();
            for(int i=0;i<=72;i++)
            {
                float a=i/72f*2*Mathf.PI;
                float ripple=1+.059f*Mathf.Sin(a*3)+.046f*Mathf.Cos(a*5);
                vertices.Add(p+new Vector3(Mathf.Cos(a)*w*ripple,0,Mathf.Sin(a)*d*ripple));
                uv.Add(new Vector2(0,Mathf.Sin(a)*d));
                if(i>0)triangles.AddRange(new[]{0,i+1,i});
            }
            PaintedSurface(name,vertices.ToArray(),triangles.ToArray(),uv.ToArray(),mat).GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        }

        private void AddMeadowFlowers()
        {
            var rng=new System.Random(41837);
            var vertices=new List<Vector3>();
            var triangles=new List<int>();
            void Flower(Vector3 p,float r)
            {
                for(int k=0;k<5;k++)
                {
                    float a=k*2*Mathf.PI/5;
                    var d=new Vector3(Mathf.Cos(a),.26f,Mathf.Sin(a));
                    var q=new Vector3(-d.z,0,d.x)*r*.40f;
                    int n=vertices.Count;
                    vertices.AddRange(new[]{p,p+d*r+q,p+d*r-q});
                    triangles.AddRange(new[]{n,n+2,n+1,n,n+1,n+2});
                }
            }
            for(int i=0;i<254;i++)
            {
                float x=(float)rng.NextDouble()*69-30,z=(float)rng.NextDouble()*47-13;
                var p=new Vector3(x,-.09f,z);
                if(!ClearDecor(p,2.54f)||Mathf.Abs(x-20)<1.6f)continue;
                if(i%3!=0&&Mathf.PerlinNoise(x*.35f+17,z*.37f+13)<.44f)continue;
                for(int j=0;j<3;j++)Flower(p+new Vector3(j*.19f,.045f*j,Mathf.Sin(i+j)*.22f),.09f+j*.019f);
            }
            PaintedSurface("Folded wildflower patches",vertices.ToArray(),triangles.ToArray(),new Vector2[vertices.Count],
                Material(new Color32(247,218,153,255),true)).GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        }

        private void BuildPaperEdge(BoardEdge edge,LineRenderer line)
        {
            if(paperTrail==null)
            {
                paperTrail=Material(new Color32(222,185,130,255),true);
                paperShortcut=Material(new Color32(116,166,147,255),true);
                paperRouteActive=Material(new Color32(255,226,138,255),true);
                paperShortcutActive=Material(new Color32(110,230,215,255),true);
            }
            var a=Point(edge.FromNodeId);
            var b=Point(edge.ToNodeId);
            bool shortcut=edge.Kind==EdgeKind.Shortcut;
            line.sharedMaterial=shortcut?paperShortcut:paperTrail;
            line.startWidth=line.endWidth=shortcut?1.56f:2.37f;
            line.positionCount=2;
            line.SetPositions(new[]{a-Vector3.up*.082f,b-Vector3.up*.082f});
            paperRoutes.Add(edge.Id,line);
            var center=(a+b)*.5f;
            var bed=Part("Inlaid trail foundation "+edge.Id,PrimitiveType.Cube,center-Vector3.up*.200f,
                new Vector3(shortcut?1.66f:2.48f,.18f,8.03f),shortcut?new Color32(98,135,121,255):new Color32(180,149,105,255));
            bed.transform.rotation=Quaternion.LookRotation(b-a);
            if(shortcut)
            {
                var direction=(b-a).normalized;
                var across=new Vector3(direction.z,0,-direction.x);
                var tip=center+direction*.68f-Vector3.up*.072f;
                Strip("Shortcut direction "+edge.Id,new[]{tip-direction*.56f+across*.33f,tip,tip-direction*.56f-across*.33f},
                    .115f,new Color32(225,239,207,255));
            }
        }

        private void BuildPaperTile(string id)
        {
            int n=int.Parse(id);
            var p=Point(id);
            bool trade=definitions.Any(d=>d.Node==id);
            Color edge=n==0?new Color32(174,60,46,255):trade?new Color32(178,126,59,255):new Color32(60,119,108,255);
            TileLayer("Tile core "+id,p-Vector3.up*.100f,1.56f,.10f,new Color32(100,81,63,255));
            TileLayer("Tile pigment "+id,p-Vector3.up*.018f,1.55f,.077f,edge);
            TileLayer("Gold bevel "+id,p+Vector3.up*.052f,1.45f,.035f,new Color32(217,176,108,255));
            TileLayer("Ivory face "+id,p+Vector3.up*.069f,1.34f,.037f,new Color32(250,226,177,255));
        }

        private void TileLayer(string name,Vector3 p,float radius,float thickness,Color color)
        {
            const int count=12;
            var v=new Vector3[count*2+1];
            var t=new List<int>();
            for(int i=0;i<count;i++)
            {
                float a=(i+.5f)*2*Mathf.PI/count;
                v[i]=new Vector3(Mathf.Cos(a)*radius,thickness,Mathf.Sin(a)*radius);
                v[count+i]=v[i]-Vector3.up*thickness;
                int j=(i+1)%count;
                t.AddRange(new[]{count*2,j,i,i,j,count+i,j,count+j,count+i});
            }
            v[count*2]=new Vector3(0,thickness,0);
            var layer=PaintedSurface(name,v,t.ToArray(),new Vector2[v.Length],Material(color));
            layer.transform.position=p;
        }

        private void MakePaperPawn(int i)
        {
            var go=new GameObject("Seat Token "+i);
            go.transform.SetParent(transform);
            var visual=new GameObject("Feet anchored paper art").AddComponent<SpriteRenderer>();
            visual.transform.SetParent(go.transform,false);
            visual.sharedMaterial=art.TokenMaterial;
            tokens[i]=go.transform;
            pawnArt[i]=visual.transform;
            go.SetActive(false);
        }

        private void MakePaperFlag(Transform root)
        {
            var fabric=Part("Pigment pennant",PrimitiveType.Cube,root.position+new Vector3(.26f,.25f,0),new Vector3(.52f,.40f,.075f),new Color32(186,169,128,255));
            fabric.transform.SetParent(root,true);
        }
    }
}
