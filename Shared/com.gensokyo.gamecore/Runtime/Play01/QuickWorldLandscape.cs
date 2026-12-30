// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        // The stream crosses the highland escarpment, widens into a lake and runs beneath the mill bridge.
        private readonly Vector2[] river = {new Vector2(90,54),new Vector2(86,51.6f),new Vector2(83.1f,50.8f),new Vector2(80.6f,48.1f),new Vector2(77.8f,47.8f),new Vector2(73,45),new Vector2(62,45),
            new Vector2(54,39),new Vector2(45,33),new Vector2(41,25),new Vector2(33,21),new Vector2(25,20),
            new Vector2(18,15),new Vector2(14,10),new Vector2(12,3),new Vector2(12,-4),new Vector2(9,-11),new Vector2(5,-15),new Vector2(6,-26)};
        private Vector2[] channel;
        private void ShapeChannel()
        {
            var smooth=new List<Vector2>();
            for(int i=0;i<river.Length-1;i++)
            {
                Vector2 a=river[Mathf.Max(0,i-1)],b=river[i],c=river[i+1],d=river[Mathf.Min(river.Length-1,i+2)];
                for(int k=0;k<5;k++){
                    float t=k/5f;
                    smooth.Add(.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));
                }
            }
            smooth.Add(river[river.Length-1]);channel=smooth.ToArray();
        }
        private static float Segment(Vector2 p,Vector2 a,Vector2 b)
        {
            var v=b-a;return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude));
        }
        private float TrailDistance(float x,float z)
        {
            var p=new Vector2(x,z);float min=999;
            for(int i=0;i<nodes.Length;i++)min=Mathf.Min(min,Segment(p,XZ(nodes[i]),XZ(nodes[(i+1)%nodes.Length])));
            for(int i=0;i<branches.Length;i++)min=Mathf.Min(min,Segment(p,XZ(nodes[branches[i]]),XZ(nodes[exits[i]])));
            return min;
        }
        private static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        private static float Dome(float x,float z,float cx,float cz,float w,float d,float h)
        {
            float a=(x-cx)/w,b=(z-cz)/d;return Mathf.Pow(Mathf.Max(0,1-a*a-b*b),1.5f)*h;
        }
        private float H(float x,float z)
        {
            float noise=Mathf.PerlinNoise(x*.11f+99,z*.11f+12);
            float ridge=Dome(x,z,86,53,16,14,16)+Dome(x,z,85,69,21,13,9)+Dome(x,z,68,74,14,9,9)
                +Dome(x,z,46,78,16,10,7)+Dome(x,z,17,79,19,10,8)+Dome(x,z,-15,54,12,15,8)
                +Dome(x,z,35,36,8,9,5)+Dome(x,z,23,40,8,7,4)+Dome(x,z,46,-16,14,8,5);
            ridge*=.85f+.32f*noise;
            float ground=-.22f+noise*.16f+ridge+Highland(x,z);
            // A level bedrock shelf supports the whole shrine footprint and blends into the mountainside.
            float shelf=Mathf.Max(Mathf.Abs(x-85)/4.8f,Mathf.Abs(z-57)/3.6f);
            ground=Mathf.Lerp(20.4f,ground,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1.65f,shelf)));
            // A natural shoulder carries the workshop floor and its front doorstep.
            float clearing=Mathf.Max(Mathf.Abs(x-44.1f)/3.3f,Mathf.Abs(z+14.8f)/3.65f);
            ground=Mathf.Lerp(1.35f,ground,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.98f,1.7f,clearing)));
            float lake=Mathf.Sqrt(Mathf.Pow((x-45)/13f,2)+Mathf.Pow((z-24)/9.8f,2))+.09f*Mathf.Sin(z*.6f+x*.2f);
            ground-=2.3f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,1.13f,lake)));
            var p=new Vector2(x,z);float nearest=999; float headwater=-1;
            for(int i=1;i<channel.Length;i++){
                Vector2 a=channel[i-1],b=channel[i];
                if(x>=Mathf.Min(a.x,b.x)-3.8f&&x<=Mathf.Max(a.x,b.x)+3.8f&&z>=Mathf.Min(a.y,b.y)-3.8f&&z<=Mathf.Max(a.y,b.y)+3.8f)
                {
                    var v=b-a;
                    float along=Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude);
                    float distance=(p-(a+along*v)).magnitude;
                    if(distance<nearest)
                    {
                        nearest=distance;
                        headwater=i<=25?i-1+along:-1;
                    }
                }
            }
            ground-=1.85f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,2.4f,nearest)));
            if(headwater>=0)
            {
                // Two bedrock lips and a plunge pool form a continuously descending watercourse.
                float bed=19.4f-2.1f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,5,headwater))
                    -5.7f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,7,headwater))
                    -1.7f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(7,12,headwater))
                    -8.0f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,14.4f,headwater))
                    -3.7f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(14.4f,25,headwater));
                ground=Mathf.Lerp(bed,ground,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,3.75f,nearest)));
            }
            // A tile has a 1.625 m radius. Reserve one whole mesh-cell diagonal
            // beyond it, so interpolated triangles cannot rise through road corners.
            // Carve only above the deck bed: streams retain their original depth.
            if(ground>-.16f && x>=-8 && x<=80 && z>=-16 && z<=72)
            {
                float shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.15f,7,TrailDistance(x,z)));
                ground=Mathf.Lerp(-.16f,ground,shoulder);
            }
            return ground;
        }

        // Folded, asymmetrical ridges read as mountain ranges even from the overview.
        private static float Peak(float x,float z,float cx,float cz,float w,float d,float height,float slant)
        {
            float dz=(z-cz)/d, dx=(x-cx)/w+slant*dz;
            return height*Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(dx)-Mathf.Abs(dz)*.84f),1.2f);
        }
        private static float Highland(float x,float z)
        {
            float massif=Peak(x,z,93,64,19,22,22,-.45f)+Peak(x,z,101,54,15,16,13,.45f);
            massif+=Peak(x,z,78,76,20,17,18,.31f)+Peak(x,z,65,83,20,15,12,-.29f);
            float north=83+5*Mathf.Sin(x*.14f)+3*Mathf.Cos(x*.27f);
            float west=-27+3*Mathf.Sin(z*.19f);
            float east=107+4*Mathf.Cos(z*.13f);
            float south=-30+3*Mathf.Sin(x*.16f);
            float belt=Mathf.Max(Mathf.Max(1-Mathf.Abs(z-north)/14,1-Mathf.Abs(x-west)/14),
                Mathf.Max(1-Mathf.Abs(x-east)/17,1-Mathf.Abs(z-south)/11));
            return massif+Mathf.Max(0,belt)*(3.4f+7.4f*Mathf.PerlinNoise(x*.079f+14,z*.078f+19));
        }
        private void Terrain()
        {
            ShapeChannel();
            // Keep the same height function and bounds; desktop shorelines need finer sampling.
            int detail=SystemInfo.graphicsShaderLevel>=45&&!Application.isMobilePlatform?2:1;
            int cols=231*detail,rows=181*detail;float step=1f/detail;
            var v=new List<Vector3>();var t=new List<int>();
            for(int j=0;j<=rows;j++)for(int i=0;i<=cols;i++)
            {
                float x=-79+i*step,z=-62+j*step;v.Add(new Vector3(x,H(x,z),z));
                if(i<cols&&j<rows){int a=j*(cols+1)+i;t.AddRange(new[]{a,a+cols+1,a+1,a+1,a+cols+1,a+cols+2});}
            }
            var terrainPaint=Painted("PigmentLandscape");
            terrainPaint.SetFloat("_QuickValley",1);
            terrainPaint.SetTexture("_StoneWash",Resources.Load<Texture2D>("Paper11/StoryStone"));
            Surface("Gensokyo valley and enclosing ridgelines",v,t,terrainPaint);
            WoodedHorizon();
            var water=Painted("Quick36Water");
            Surface("Mist Lake and its stream bed",new List<Vector3>{new Vector3(0,-.91f,-28),new Vector3(0,-.91f,56),new Vector3(88,-.91f,56),new Vector3(88,-.91f,-28)},
                new List<int>{0,1,2,0,2,3},water,new List<Vector2>{new Vector2(.22f,0),new Vector2(.22f,82),new Vector2(.82f,82),new Vector2(.82f,0)});
            var vv=new List<Vector3>();var uu=new List<Vector2>();var tt=new List<int>();int n=0;
            // Surface the high stream until it reaches the lake water table.
            for(int k=0;k<channel.Length-1;k++)for(int s=0;s<3;s++)
            {
                var xy=Vector2.Lerp(channel[k],channel[k+1],s/3f);var forward=(channel[k+1]-channel[k]).normalized;
                var cross=new Vector2(-forward.y,forward.x);
                float breadth=.75f+.17f*Mathf.Sin(n*.25f)+.08f*Mathf.Sin(n*.64f);
                for(int side=-1;side<=1;side+=2){var pt=xy+cross*side*breadth;
                    vv.Add(new Vector3(pt.x,Mathf.Max(-.912f,H(xy.x,xy.y)+.39f),pt.y));uu.Add(new Vector2((side+1)*.5f,n*.21f));}
                if(n>0){int a=n*2;tt.AddRange(new[]{a-2,a,a-1,a-1,a,a+1});}n++;
            }
            var streamPaint=new Material(water){name="Jade stream flow"};streamPaint.SetFloat("_Stream",1);
            materials.Add("Quick36Stream",streamPaint);
            Surface("Silver cascade",vv,tt,streamPaint,uu);
            BakeWaterDepth(water);
            Rocks();
            LakeGarden();
        }
        private Texture2D waterDepthWash;
        private void BakeWaterDepth(Material water)
        {
            // One small, terrain-derived mask gives the real shoreline a shallow colour.
            // It needs no depth prepass, camera texture or per-frame CPU work on Web/mobile.
            const int size=256;var pixels=new byte[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float worldX=-40+(x+.5f)*160/size,worldZ=-40+(y+.5f)*160/size;
                pixels[y*size+x]=(byte)Mathf.RoundToInt(Mathf.Clamp01((-.91f-H(worldX,worldZ))/2.4f)*255);
            }
            waterDepthWash=new Texture2D(size,size,TextureFormat.R8,false,true){name="Terrain water depth wash",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            waterDepthWash.SetPixelData(pixels,0);waterDepthWash.Apply(false,true);water.SetTexture("_DepthWash",waterDepthWash);
        }
        private void BasaltOrgan()
        {
            // Close-set polygonal basalt columns share a buried base and frame the mouth of the cavern.
            var sides=new List<Vector3>();var walls=new List<int>();
            var caps=new List<Vector3>();var capIndices=new List<int>();
            for(int j=0;j<18;j++)
            {
                float x=21.8f+j*.76f,z=72.25f+.85f*Mathf.Cos(j*.48f);
                float bed=H(x,z)-.65f,height=2.45f+1.5f*(.5f+.5f*Mathf.Cos(j*.49f))+.92f*Mathf.Sin(j*2.06f);
                var top=new Vector3(x+.22f,bed+height,z-.10f);
                for(int k=0;k<6;k++)
                {
                    Vector3 Ring(int m)=>new Vector3(.83f*Mathf.Cos(m*Mathf.PI/3),0,1.10f*Mathf.Sin(m*Mathf.PI/3));
                    var v=Ring(k);var w=Ring(k+1);int n=sides.Count;
                    sides.Add(new Vector3(x,bed,z)+v);sides.Add(top+v*.89f);sides.Add(top+w*.89f);sides.Add(new Vector3(x,bed,z)+w);
                    walls.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                    n=caps.Count;caps.Add(top);caps.Add(top+w*.89f);caps.Add(top+v*.89f);capIndices.AddRange(new[]{n,n+1,n+2});
                }
            }
            var rock=DistrictPaint("Basalt Portal",0);
            Surface("Basalt colonnade",sides,walls,rock,sides.ConvertAll(p=>new Vector2((p.x+p.z)*.65f,p.y*.85f)));
            Surface("Weathered basalt caps",caps,capIndices,rock,caps.ConvertAll(p=>new Vector2(p.x,p.z)));
        }

        private void LakeGarden()
        {
            // A single mesh per pigment paints floating lily leaves and flowers along the sheltered bank.
            var leaves=new List<Vector3>();var indices=new List<int>();
            var flowers=new List<Vector3>();var petals=new List<int>();
            var random=new System.Random(4331);
            for(int j=0;j<132;j++)
            {
                float a=(float)random.NextDouble()*2.35f-1.2f;
                float r=.69f+.24f*(float)random.NextDouble();
                float x=45+12.4f*r*Mathf.Cos(a),z=24+9.1f*r*Mathf.Sin(a);
                if(H(x,z)>-1.08f)continue;
                var center=new Vector3(x,-.875f,z);float size=.15f+.31f*(float)random.NextDouble();
                float spin=(float)random.NextDouble()*6.28f;
                for(int k=0;k<7;k++)
                {
                    Vector3 Edge(int n)=>center+new Vector3(Mathf.Cos(spin+n*.795f)*size,0,Mathf.Sin(spin+n*.795f)*size*.86f);
                    int n=leaves.Count;leaves.Add(center);leaves.Add(Edge(k+1));leaves.Add(Edge(k));indices.AddRange(new[]{n,n+1,n+2});
                }
                if(j%5==0)for(int k=0;k<6;k++)
                {
                    float angle=k*Mathf.PI/3;var tip=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.19f;
                    var cross=new Vector3(-tip.z,0,tip.x)*.39f;
                    int n=flowers.Count;flowers.Add(center+Vector3.up*.04f);flowers.Add(center+tip*.6f+cross+Vector3.up*.12f);
                    flowers.Add(center+tip+Vector3.up*.20f);flowers.Add(center+tip*.6f-cross+Vector3.up*.12f);
                    petals.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+2,n+1,n,n+3,n+2,n});
                }
            }
            Surface("Lake lily leaves",leaves,indices,Ink("72946A"));Surface("Lotus petals",flowers,petals,Ink("E7A8AB"));
        }

        // Keep the workshop doorway in view from the southern approach.
        private static bool WorkshopApproach(float x,float z)=>x>32 && x<49 && z> -32 && z< -16;
        private void WoodedHorizon()
        {
            // Distant groves have the same trunks and layered paper crowns as the playable foreground.
            var forest=new System.Random(2709);
            for(int i=0;i<540;i++){
                float x=-34+(float)forest.NextDouble()*150,z=-30+(float)forest.NextDouble()*121;
                float edge=Mathf.Min(Mathf.Min(x+14,94-x),Mathf.Min(z+16,74-z));
                if(WorkshopApproach(x,z)||!RootableGround(x,z)||edge>0||edge< -15||Mathf.PerlinNoise(x*.105f+2,z*.104f+3)<.43f)continue;
                Place(z>68&&x>36&&x<66?"Bamboo":i%3==0?"Broadleaf":"Pine",x,z,i*137,.82f+(float)forest.NextDouble()*.45f,null,false);
            }
        }


        private void Rocks()
        {
            var v=new List<Vector3>();var t=new List<int>();
            var random=new System.Random(725);float R()=>(float)random.NextDouble();
            void Boulder(float x,float z,float width,float height,float depth)
            {
                if(TrailDistance(x,z)<Mathf.Max(width,depth)+1.85f)return;
                float y=H(x,z)-height*.16f;
                var top=new Vector3(x+.16f*width,y+height,z+.07f*depth);
                var rim=new Vector3[7];var upper=new Vector3[7];float angle=R()*6.28f;
                for(int i=0;i<7;i++){
                    float a=angle+i*6.283f/7;
                    rim[i]=new Vector3(x+Mathf.Cos(a)*width*(.85f+R()*.2f),y,z+Mathf.Sin(a)*depth*(.85f+R()*.2f));
                    upper[i]=Vector3.Lerp(rim[i],top,.22f+R()*.34f)+Vector3.up*height*.22f;
                }
                void Tri(Vector3 a,Vector3 b,Vector3 c){int n=v.Count;v.Add(a);v.Add(b);v.Add(c);t.AddRange(new[]{n,n+1,n+2});}
                for(int i=0;i<7;i++){int j=(i+1)%7;Tri(rim[i],upper[i],upper[j]);Tri(rim[i],upper[j],rim[j]);Tri(upper[i],top,upper[j]);}
            }
            // Slabs frame the cascade but leave its water channel open.
            for(int i=0;i<14;i++){
                int k=1+i%12;var tangent=(channel[k+1]-channel[k]).normalized;var across=new Vector2(-tangent.y,tangent.x);
                var p=channel[k]+across*((i%2==0?1:-1)*(2.85f+R()*2.1f));Boulder(p.x,p.y,.85f+R()*1.2f,.45f+R()*.85f,.75f+R()*.55f);
            }
            for(int i=0;i<66;i++){
                float a=R()*6.28f;float x=45+Mathf.Cos(a)*(12.7f+R()*1.1f),z=24+Mathf.Sin(a)*(9.5f+R());
                if(H(x,z)<-1.22f)continue;
                Boulder(x,z,.28f+R()*.57f,.20f+R()*.47f,.29f+R()*.48f);
            }
            Surface("Weathered escarpment and lake stones",v,t,Painted("PigmentLandscape"));
        }
        Texture2D groundShade;
        // A single terrain-space wash anchors the miniatures even beyond the shadow cascades.
        private void BakeGroundShade()
        {
            const int size=1024;
            const float pixels=size/160f;
            var mask=new byte[size*size];
            foreach(var item in scenery){
                var bounds=item.bounds;
                var center=item.transform.position;
                float x=(center.x+40-.17f*bounds.size.y)*pixels,z=(center.z+40+.08f*bounds.size.y)*pixels;
                float w=(bounds.extents.x*1.17f+.35f)*pixels,d=(bounds.extents.z*1.2f+.5f)*pixels;
                for(int j=Mathf.Max(0,(int)(z-d));j<=z+d&&j<size;j++)
                    for(int i=Mathf.Max(0,(int)(x-w));i<=x+w&&i<size;i++){
                        float u=(i-x)/w,v=(j-z)/d;
                        float shade=Mathf.SmoothStep(0,1,(1-u*u-v*v)*1.65f);
                        int k=j*size+i;
                        mask[k]=(byte)Mathf.Max(mask[k],shade*255);
                    }
            }
            groundShade=new Texture2D(size,size,TextureFormat.R8,false,true){name="Valley shade",wrapMode=TextureWrapMode.Clamp};
            groundShade.SetPixelData(mask,0);groundShade.Apply(false,true);
            Painted("PigmentLandscape").SetTexture("_Shade",groundShade);
            foreach(var pair in materials)if(pair.Key.StartsWith("Court ",StringComparison.Ordinal))pair.Value.SetTexture("_Shade",groundShade);
        }
        private void Yard(float x,float z,float width,float depth,string color,float angle=0)
        {
            var yard=Box("Garden courtyard",x,-.048f,z,width,.08f,depth,color,angle);
            if(tour||width<4)return;
            string key="Court "+color;
            if(!materials.TryGetValue(key,out var stone)){
                stone=new Material(DistrictPaint("Garden",0)){name=key};
                stone.SetColor("_BaseColor",Tint(color));stone.SetFloat("_TextureStrength",.58f);
                stone.SetTextureScale("_BaseMap",new Vector2(.85f,.85f));materials.Add(key,stone);
            }
            yard.GetComponent<Renderer>().sharedMaterial=stone;
            // Low coping frames the court without changing its footprint or blocking a route.
            var turn=Quaternion.Euler(0,angle,0);
            for(int side=-1;side<=1;side+=2){
                var a=new Vector3(x,0,z)+turn*new Vector3(0,0,side*depth*.5f);
                var b=new Vector3(x,0,z)+turn*new Vector3(side*width*.5f,0,0);
                Box("Court coping",a.x,.004f,a.z,width+.12f,.06f,.14f,"9B9D87",angle);
                Box("Court coping",b.x,.004f,b.z,.14f,.06f,depth+.12f,"9B9D87",angle);
            }
        }
        private void Fence(float x,float z,float length,float angle,string paint)
        {
            var r=Quaternion.Euler(0,angle,0)*Vector3.right;
            for(int i=0;i<=Mathf.CeilToInt(length/1.8f);i++)
            {
                var p=new Vector3(x,0,z)+r*((i/(float)Mathf.CeilToInt(length/1.8f)-.5f)*length);
                Box("Fence post",p.x,.56f,p.z,.16f,1.12f,.16f,paint);
            }
            foreach(float y in new[]{.34f,.79f})Box("Garden rail",x,y,z,length,.115f,.12f,paint,angle);
        }
        private void Region(string name,float x,float z,float h)
        {
            var pos=new Vector3(x,h,z);
            Stamp(name,pos,14,true);
        }
        private void Districts()
        {
            Yard(6.7f,7.2f,10,10,"C5BEA2");
            Place("Hakurei Hall",7.15f,9.8f,-7,1.11f,0);Place("Hakurei Torii",6,3.3f,-7,1.06f,0);
            Place("Stone Lantern",3.2f,4,2,1.1f,0);Place("Stone Lantern",8.8f,4,1,1.1f,0);
            Fence(9.6f,12.8f,5,-6,"915746");Place("Cherry",5.3f,15.4f,35,1.32f);
            Place("Schoolhouse",-6,9,24,.69f);Place("Cherry",-5.6f,4.8f,12,1.06f);
            Region("博丽神社",4,8,7.2f);

            Place("Vermilion Crossing",12,0,0,1,-.020f).transform.localScale=new Vector3(1.30f,1,1);
            Place("Mill House",16,4.9f,-12,.94f);
            Yard(26,8.4f,15,11,"B9A880",-4);
            Place("Market Shop",23,5.22f,-5);Place("Schoolhouse",30.6f,6,13,.97f);
            Place("Rice Granary",22.8f,12.1f,12,.91f);Place("Market Shop",29,13,160,.90f);
            Place("Mill House",30.1f,-7.5f,176,.79f);
            for(int j=0;j<3;j++){Yard(21.8f+j*3.05f,-6,2.64f,5.5f,"8C7753");for(int r=0;r<4;r++)Box("Crop rows",20.76f+j*3.05f+r*.67f,.11f,-6,.35f,.25f,5.1f,r%2==0?"8EAA4B":"798C45");}
            Fence(24.8f,-9.2f,10,0,"836945");Place("Broadleaf",34.5f,12,2,1.23f);Region("人间之里",25,7,6.4f);

            Place("Marisa Atelier",44.1f,-14.8f,13,1.05f);Place("Market Shop",54,-11,140,.74f);
            for(int i=0;i<19;i++){float x=47+Mathf.Sin(i*2.41f)*(2+i%6),z=-14+Mathf.Cos(i*2.41f)*(2+i%5);float h=H(x,z);
                Box("Mushroom stem",x,h+.27f,z,.19f,.54f,.21f,"E3D5B1");
                Solid("Vermilion mushroom",PrimitiveType.Sphere,new Vector3(x,h+.55f,z),new Vector3(.73f,.39f,.73f),i%3==0?"DFA44F":"A9514A");}
            Region("魔法森林",46,-11,7.1f);

            Yard(74,15.8f,13,15,"B9A99A");
            Place("Scarlet Manor",75.4f,16,36,1.24f,0);Place("Clock Pavilion",74.1f,23,-83,.90f);
            Place("Rose Conservatory",78.6f,8.3f,26,.88f);Fence(68.1f,19.6f,6.5f,90,"944C49");Fence(68.1f,11.5f,6.2f,90,"944C49");
            for(int j=0;j<6;j++){float z=6.1f+j*3.45f;
                Box("Rose hedge",67.4f,.41f,z,.57f,.75f,1.8f,"496D54");
                for(int f=0;f<3;f++)Solid("Rose",PrimitiveType.Sphere,new Vector3(67.4f,.82f,z+(f-1)*.43f),new Vector3(.31f,.22f,.32f),"A94857");}
            var crossing=Place("River Bridge",54,39,54,1,.01f).transform;
            crossing.localScale=new Vector3(1.76f,.92f,.82f);
            Walk(50.4f,44,52.2f,41.6f,1.15f);
            Walk(55.9f,36.4f,58.5f,34.2f,1.15f);
            // The board itself spans the mountain stream. Side beams and piers bear its deck.
            for(int side=-1;side<=1;side+=2)
            {
                float x=64+side*1.37f;
                Box("Board bridge fascia",x,-.035f,45.0f,.22f,.4f,5.9f,"876748");
                Box("Board bridge rail",x,.64f,45.0f,.12f,.13f,5.9f,"997249");
                for(int j=0;j<3;j++)Box("Board bridge trestle",x,-.39f,42.15f+j*2.85f,.18f,2.29f,.18f,"705945");
            }
            Region("雾之湖",45,24,1.4f);
            Region("红魔馆",75,16,10.5f);
            crimson=Root("Scarlet mist lanterns").transform;
            for(int i=0;i<13;i++){float ang=i*.49f;float x=74+Mathf.Cos(ang)*7,z=16+Mathf.Sin(ang)*8;
                var orb=Solid("Red mist mote",PrimitiveType.Sphere,new Vector3(x,1.7f+.62f*Mathf.Sin(i*2.3f),z),new Vector3(.46f,.58f,.46f),"DD556A");orb.transform.SetParent(crimson,true);}
            crimson.gameObject.SetActive(false);

            Place("Market Shop",76.8f,34,247,.88f);Place("Mill House",77.4f,41,-80,.75f);
            float shrineY=H(85,57);
            Solid("Stone shrine terrace",PrimitiveType.Cylinder,new Vector3(85,shrineY+.03f,57),new Vector3(8,.38f,6.7f),"82927D");
            Place("Summit Sanctuary",85,57,2,.71f,shrineY+.41f);Place("Hakurei Torii",80.3f,57.5f,75,.73f);
            Region("妖怪之山",81,52,15.1f);

            Yard(51,62.8f,12,6,"B3A88C");Place("Lunar Apothecary",51,63,4,1.02f);
            Place("Temple Gate",56.2f,60.45f,12,.55f);Fence(49.3f,66,10,0,"899955");Fence(45.2f,62.5f,6,90,"899955");
            Place("Market Shop",39.8f,61.6f,7,.68f);Region("迷途竹林",50,62,6.9f);

            Place("Basalt Portal",27.8f,69.1f,-12,1.04f);Place("Market Shop",34.6f,70,-14,.83f);
            BasaltOrgan();
            Place("Stone Lantern",25,67.7f,20,1.4f);Place("Stone Lantern",30.2f,67.7f,22,1.4f);Region("旧地狱",28,67,7.2f);

            Place("Hakurei Hall",7.4f,64.3f,8,.90f);Place("Temple Gate",7.9f,60.2f,0,.65f);
            for(int i=0;i<5;i++)Place("Cherry",-6+i*3.1f,68+Mathf.Sin(i*2)*2.4f,i*25,.90f+i%3*.14f);
            Place("Schoolhouse",-7.5f,49,24,.83f);Region("白玉楼",4,64,8);
            Yard(8.6f,29,10.6f,13,"C0B497");Place("Temple Gate",6,25.7f,8,.93f);
            Place("Pilgrim Pagoda",8.5f,32.8f,8,.89f);Place("Garden Bell",14.3f,32.4f,-22,.85f);
            Place("Stone Lantern",3.7f,29.3f,5,1.05f);Place("Stone Lantern",9.8f,27.4f,20);
            Place("Market Shop",-6.3f,24.2f,85,.77f);Place("Cherry",13.1f,27,65,.98f);Region("命莲寺",7,30,7);
            VillageLanes();
            GardenWalks();
            Hinterland();
        }

        private void VillageLanes()
        {
            // Winding hemp-coloured alleys connect the shop fronts and south-bank fields.
            Walk(18,3,34,3,1.12f);
            Walk(19,3,19,15,1.34f);
            Walk(19,10,33,9,1.18f);
            Walk(29,14,31.8f,15.5f,1.12f);
            Walk(15,-3.1f,34,-3.3f,1.25f);
            Walk(15,-3.1f,15,-14,1.15f);
            Walk(15,-12.5f,30,-12.5f,1.15f);
            Place("Dye Workshop",18.1f,-6.8f,90,.78f);
            Place("Rice Granary",18.1f,-16.1f,164,.94f);
            Place("Dye Workshop",24.1f,-16.3f,185,.78f);
            Place("Tea Booth",31,-13.9f,125,.84f);
            Place("Tea Booth",18.1f,10.3f,82,.66f);
            Place("Tea Booth",31.8f,17,175,.66f);
            Place("Dye Workshop",34.8f,6.0f,-24,.75f);
            Place("Tea Booth",35,13.3f,-50,.8f);
            Fence(23.8f,-19.0f,7.5f,1,"776649");
            Fence(34.8f,9.5f,3.4f,14,"836945");
            for(int i=0;i<3;i++)
            {
                float x=20.9f+i*2.65f;
                Yard(x,-11.0f,2.4f,2.5f,"8D9563");
                for(int j=0;j<3;j++)Box("Seedling furrow",x-.65f+j*.63f,.07f,-11,.21f,.16f,2.22f,"AABC61");
            }
        }

        private void Walk(float x,float z,float endX,float endZ,float width)
        {
            var start=new Vector2(x,z);var end=new Vector2(endX,endZ);
            var side=new Vector2(-(endZ-z),endX-x).normalized*width*.5f;
            int steps=Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(start,end)));
            var vertices=new List<Vector3>();var indices=new List<int>();
            for(int i=0;i<=steps;i++)
            {
                var center=Vector2.Lerp(start,end,i/(float)steps);
                for(int j=-1;j<=1;j+=2)
                {
                    var q=center+side*j;vertices.Add(new Vector3(q.x,H(q.x,q.y)+.075f,q.y));
                }
                if(i>0){int a=i*2;indices.AddRange(new[]{a-2,a-1,a,a,a-1,a+1});}
            }
            Surface("Packed earth lane",vertices,indices,Ink("C7AE83"));
        }

        private void GardenWalks()
        {
            for(int i=0;i<6;i++)Box("Shrine stepping stone",6.0f+i*.1f,.055f,3.6f+i*.49f,1.66f,.13f,.41f,"B7AD98",-7);
            Fence(2.2f,9.7f,5.3f,90,"9A5542");
            Place("Tea Booth",-5.1f,-3.6f,147,.74f);
            Place("Festival Ema",3.0f,12.2f,72,.77f,0);
            Place("Stone Lantern",9.9f,11.3f,18,.78f);
            Walk(67.8f,14.8f,74.3f,13.1f,1.7f);
            Walk(70.4f,8,70.4f,22,1.1f);
            for(int i=0;i<4;i++)
            {
                float x=69+i%2*3.2f,z=9+i/2*12;
                Yard(x,z,2.1f,1.7f,"B39576");
                for(int j=0;j<3;j++)
                    Solid("Manor rose bed",PrimitiveType.Sphere,new Vector3(x-.55f+j*.55f,.40f,z),new Vector3(.7f,.72f,.8f),j==1?"CB7984":"A55266");
            }
            Walk(46,59.4f,55,59.4f,1.15f);
            Place("Stone Lantern",47,60,0,.75f);Place("Stone Lantern",53,60,0,.75f);
            Place("Tea Booth",57.5f,65.3f,55,.68f);
            Fence(9.3f,35.8f,9.1f,-5,"8F7863");
            Walk(5,27,8.5f,30,1.35f);
            Place("Stone Lantern",11.1f,30,5,.9f);
            Place("Temple Gate",1.8f,64.5f,90,.69f);
        }

        private void Hinterland()
        {
            // Clustered vegetation follows the forest edge, leaving the circular pads and shortcuts free.
            var random=new System.Random(5066);
            void Copse(float cx,float cz,float rx,float rz,int count,string species,float scale)
            {
                for(int i=0;i<count;i++){
                    float theta=i*2.39996f;
                    float radius=Mathf.Sqrt((i+.48f)/count);
                    float x=cx+Mathf.Cos(theta)*rx*radius,z=cz+Mathf.Sin(theta)*rz*radius;
                    if(WorkshopApproach(x,z)||!RootableGround(x,z)||TrailDistance(x,z)<4.5f||H(x,z)<-.48f||PlotOverlap(plots,new Vector3(x,0,z),.76f))continue;
                    Place(species,x,z,(float)random.NextDouble()*360,scale*(.77f+.45f*(float)random.NextDouble()));
                }
            }
            Copse(55,69,10,4.6f,28,"Bamboo",1.16f);Copse(51,49,9,4,23,"Bamboo",.95f);
            Copse(49,-19,11,5,31,"Pine",1.43f);Copse(56,-15,7,6,20,"Broadleaf",1.18f);
            Copse(-10,66,11,6.5f,20,"Cherry",1.22f);Copse(83,72,15,6,32,"Pine",1.18f);
            Copse(35,78,27,5.2f,42,"Pine",1.15f);Copse(-18,25,5,24,33,"Broadleaf",1.25f);
            Copse(73,-16,15,7,26,"Broadleaf",1.13f);
        }
        private static bool PlotOverlap(List<Bounds> occupied,Vector3 p,float margin)
        {
            for(int i=0;i<occupied.Count;i++){var bounds=occupied[i];if(p.x>bounds.min.x-margin&&p.x<bounds.max.x+margin&&p.z>bounds.min.z-margin&&p.z<bounds.max.z+margin)return true;}
            return false;
        }
        private bool RootableGround(float x,float z)
        {
            // Check the whole root footprint, including authored groves and distant trees.
            float center=H(x,z);
            for(int axis=0;axis<8;axis++){
                float angle=axis*Mathf.PI*.25f;
                if(Mathf.Abs(H(x+Mathf.Cos(angle)*1.1f,z+Mathf.Sin(angle)*1.1f)-center)>.48f)return false;
            }
            return true;
        }
        private void Grow()
        {
            var random=new System.Random(8701);
            float R()=>(float)random.NextDouble();
            var trees=new List<Vector2>();
            for(int i=0;i<1650;i++)
            {
                float x=-24+R()*124,z=-22+R()*106,h=H(x,z);
                if(WorkshopApproach(x,z)||h<-.35f||TrailDistance(x,z)<5.05f||PlotOverlap(plots,new Vector3(x,0,z),1.8f))continue;
                if(Mathf.PerlinNoise(x*.084f,z*.081f)<.46f)continue;
                bool tooNear=false;foreach(var treePosition in trees){if((treePosition-new Vector2(x,z)).sqrMagnitude<8){tooNear=true;break;}}if(tooNear)continue;
                if(x>18&&x<30&&z>-10&&z<-2||x>44&&x<57&&z>58&&z<67)continue;
                string species=x>39&&x<64&&z>50?"Bamboo":x<12&&z>40||x<12&&z<18&&R()<.51f?"Cherry":h>1||R()<.3f?"Pine":"Broadleaf";
                float yaw=R()*360,scale=.76f+R()*.59f;
                // Trees need a rootable ledge: a billboard on a near-vertical face reads as floating foliage.
                if(!RootableGround(x,z))continue;
                if(!TreeCanopyClearsEstate(x,z,species,scale,yaw))continue;
                Place(species,x,z,yaw,scale,h,false);trees.Add(new Vector2(x,z));
            }
            // Compile the meadow into one mesh rather than creating thousands of grass objects.
            var v=new List<Vector3>();var t=new List<int>();
            var patches=new List<Vector3>();var pt=new List<int>();
            for(int i=0;i<2100;i++)
            {
                float x=-20+R()*116,z=-18+R()*98,h=H(x,z);
                float cluster=Mathf.PerlinNoise(x*.16f+43,z*.16f+17);
                if(h<-.45f||cluster<.53f||TrailDistance(x,z)<2.1f||PlotOverlap(plots,new Vector3(x,h,z),.55f))continue;
                float tall=.12f+R()*.14f;
                for(int side=-1;side<=1;side+=2){
                    int n=v.Count;v.Add(new Vector3(x-.07f,h+.015f,z-.06f));v.Add(new Vector3(x+side*.14f,h+tall,z+.17f));
                    v.Add(new Vector3(x+.08f,h+.015f,z-.06f));t.AddRange(new[]{n,n+1,n+2});
                }
                if(i%19==0&&cluster>.60f){int n=patches.Count;float w=.08f+R()*.05f;patches.Add(new Vector3(x-w,h+tall,z));patches.Add(new Vector3(x,h+tall+.08f,z+w));patches.Add(new Vector3(x+w,h+tall,z));patches.Add(new Vector3(x,h+tall+.07f,z-w));pt.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            }
            var grass=Surface("Meadow brushstrokes",v,t,Ink("6C8F57"));grass.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;Surface("Flowering meadow",patches,pt,Ink("D8D8A8"));
        }
    }
}
