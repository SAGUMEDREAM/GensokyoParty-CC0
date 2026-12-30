// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private void BuildTourLandscape(Vector3[] pos)
        {
            var roads = new List<(Vector2 a, Vector2 b)>();
            void Edge(int a, int b) => roads.Add((XZ(pos[a]), XZ(pos[b])));
            for (int i = 0; i < 48; i++) Edge(i, (i + 1) % 48);
            for (int i = 0; i < 8; i++)
            {
                int branch = 48 + 3 * i;
                Edge(6*i, branch); Edge(branch, branch+1); Edge(branch+1, branch+2); Edge(branch+2, 6*i+2);
            }
            float Clearance(float x, float z)
            {
                float min = 150;
                foreach (var edge in roads) min = Mathf.Min(min, Segment(new Vector2(x,z), edge.a, edge.b));
                return min;
            }
            // The inner valley drains into Misty Lake without crossing a movement edge.
            float RiverZ(float x) => 6 - .18f*x + 4.4f*Mathf.Sin(x*.13f);
            float Channel(float x,float z)
            {
                float t=Mathf.Clamp01((x+34)/10)*Mathf.Clamp01((43-x)/5);
                return t*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.1f,4.6f,Mathf.Abs(z-RiverZ(x)))));
            }
            float Basin(float x,float z) => Mathf.Sqrt(Mathf.Pow((x-38)/13,2)+Mathf.Pow((z+2)/12,2));
            float Elevation(float x,float z)
            {
                float mountains=Peak(x,z,34,76,26,24,24,-.39f)+Peak(x,z,57,70,29,20,18,.27f)
                    +Peak(x,z,-14,71,34,15,13,-.24f)+Peak(x,z,-66,45,23,27,13,.21f)
                    +Peak(x,z,85,16,16,42,10,.24f)+Peak(x,z,-85,-10,20,35,11,.3f)
                    +Dome(x,z,-7,11,15,15,5)+Dome(x,z,-14,-9,16,14,3);
                // The 2 m triangulation needs a whole cell diagonal beyond the 1.625 m pad radius.
                if (mountains > 0) mountains *= Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.5f,8.5f,Clearance(x,z)));
                return -.19f - 2.2f*Channel(x,z) + mountains*(1-Channel(x,z))*(.86f+.26f*Mathf.PerlinNoise(x*.15f+20,z*.14f+10))
                    - 2.0f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,1.13f,Basin(x,z))));
            }
            var groundVertices = new List<Vector3>(); var groundTriangles = new List<int>();
            const int cols=143, rows=120;
            for (int j=0;j<=rows;j++) for(int i=0;i<=cols;i++)
            {
                float x=-144+i*2,z=-118+j*2;
                groundVertices.Add(new Vector3(x,Elevation(x,z),z));
                if(i==cols || j==rows) continue;
                int n=j*(cols+1)+i;
                groundTriangles.AddRange(new[]{n,n+cols+1,n+1,n+1,n+cols+1,n+cols+2});
            }
            Surface("八方山野 · 连续地表",groundVertices,groundTriangles,Painted("PigmentLandscape"));
            // A level water table intersects a carved basin; its hidden rectangular edges are above the bed only inside the shore.
            Surface("山涧入湖",new List<Vector3>{new Vector3(-36,-.67f,-10),new Vector3(-36,-.67f,25),new Vector3(38,-.67f,25),new Vector3(38,-.67f,-10)},new List<int>{0,1,2,0,2,3},Painted("Quick36Water"),new List<Vector2>{Vector2.zero,Vector2.up*15,new Vector2(1,15),Vector2.right});
            Surface("雾之湖",new List<Vector3>{new Vector3(20,-.63f,-17),new Vector3(20,-.63f,13),new Vector3(55,-.63f,13),new Vector3(55,-.63f,-17)},
                new List<int>{0,1,2,0,2,3},Painted("Quick36Water"),new List<Vector2>{new Vector2(0,0),new Vector2(0,15),new Vector2(1,15),new Vector2(1,0)});
            void Building(string model,float x,float z,float yaw=0,float scale=1)
                =>Place(model,x,z,yaw,scale,Elevation(x,z));
            void Lane(float x,float z,float w,float depth,string color="C4AF8D")
                =>Box("砂利敷き",x,-.12f,z,w,.18f,depth,color);
            void Prop(string name,float x,float y,float z,float w,float h,float depth,string hex)
                =>Box(name,x,y,z,w,h,depth,hex);

            // Shrine precinct, a continuous commercial frontage and the village's back lanes.
            Lane(-58,-23,13,12); Building("Hakurei Hall",-59,-20,7,1.15f); Building("Hakurei Torii",-57,-28,0,.84f);
            Building("Festival Ema",-40,-26,12,.83f); Building("Stone Lantern",-43,-26,0,.9f);
            Building("Stone Lantern",-54,-26,0,.9f); Building("Festival Ema",-40,-45,172,.9f);
            Lane(5,-33.5f,33,6); Lane(4,-28,1.5f,8);
            Building("Schoolhouse",0,-32,0,.88f); Building("Market Shop",8,-32,0,.9f);
            Building("Tea Booth",15,-33,-8,1.02f); Building("Dye Workshop",-8,-32,5,.9f);
            Building("Rice Granary",-6,-24,18,.9f); Building("Mill House",1,-23,29,.85f);
            Building("Dye Workshop",10,-24,158,.82f); Building("Schoolhouse",17,-24,169,.75f);
            Building("Mill House",-8,-55,155,1.01f); Building("Market Shop",25,-48,-4,.95f);
            // Terakoya's writing board and attached low benches.
            Prop("寺子屋 · 黑板",0,1.27f,-35.32f,2.3f,1.15f,.15f,"405E58");
            for(int i=0;i<3;i++) Prop("习字长凳",-1.3f+1.25f*i,.38f,-36.28f,.94f,.27f,.42f,"BFA074");
            // Suzunaan's open shelves are visible along the road-facing wall.
            for(int shelf=0;shelf<3;shelf++)
            {
                float y=.36f+.51f*shelf;
                Prop("铃奈庵 · 书架",8,y,-34.9f,3,.12f,.66f,"765944");
                for(int i=0;i<8;i++) Prop("彩纸书脊",6.83f+i*.33f,y+.23f,-34.95f,.25f,.33f+.04f*(i%3),.46f,
                    new[]{"A4514C","C59650","547875","E1CF9D"}[(shelf+i)%4]);
            }
            Building("Tea Booth",27,-46,-25,.65f);
            for(int i=0;i<4;i++)
                Solid("鲵吞亭 · 酒樽",PrimitiveType.Cylinder,new Vector3(23.3f+i*.71f,.61f,-45.6f),new Vector3(.63f,.61f,.63f),"AD7955");
            for(int i=0;i<3;i++) Building("Stone Lantern",20+i*1.45f,-45.8f,0,.43f);
            for(int field=0;field<5;field++)
            {
                float x=-5+field*3.8f;
                Lane(x,-16,3.35f,7.1f,"9B8158");
                for(int row=0;row<5;row++)
                    Prop("人里田垄",x,.02f,-18.8f+row*1.3f,2.91f,.17f,.54f,row%2==0?"94AC5B":"B5BC66");
            }
            Place("River Bridge",6,RiverZ(6),0,1.12f,0);
            Building("Mill House",5,-6,15,.70f);
            Building("Forest Shop",18,-17,30,.81f); Building("Marisa Atelier",43,-31,-15,1.02f);
            for(int i=0;i<3;i++)
            {
                float x=17.45f+i*.9f;
                Prop("香霖堂 · 古物摊案",x,.54f,-20,.78f,.24f,.61f,"90694B");
                Solid("古器",i==1?PrimitiveType.Cylinder:PrimitiveType.Sphere,new Vector3(x,.87f,-20),
                    new Vector3(.5f,.31f+.14f*i,.5f),i==0?"78A8B6":"BD954A");
            }
            Building("Scarlet Manor",73,2,8,1.15f); Building("Clock Pavilion",74,10,14,.81f);
            Building("Rose Conservatory",72,-6,8,.86f);
            Building("Summit Sanctuary",39,41,5,.9f); Building("Hakurei Torii",38,36,4,.68f);
            Building("Mill House",40,30,0,.94f); Building("Dye Workshop",45,31,10,.74f);
            for(int i=0;i<2;i++){
                Solid("河童工坊 · 铜管",PrimitiveType.Cylinder,new Vector3(42.8f+i*.8f,1.6f,30),
                    new Vector3(.33f,1.75f-i*.48f,.33f),"58968F");
            }
            // A stepped cataract, fed by a source pool on a three-tier stone ledge.
            for(int i=0;i<3;i++)
            {
                float z=23+i*1.45f,top=2+i*1.7f;
                Prop("九天瀑布 · 岩阶",39,top*.5f-.18f,z,5.7f-.45f*i,top,2.1f,"70867F");
                Prop("瀑顶水面",39,top-.13f,z,2.7f-i*.32f,.14f,1.94f,"88C5CA");
                for(int k=0;k<6;k++)
                    Prop("水帘",37.95f+k*.40f,top-.94f,z-1.07f,.31f,1.72f,.08f,k%3==1?"DAE9DD":"87C5CA");
            }
            Building("Basalt Portal",18,13,-13,.83f); Building("Tea Booth",14,13,-16,.68f);
            for(int i=0;i<7;i++)
                TourCrystal(16+1.4f*Mathf.Cos(i),12+2.4f*Mathf.Sin(i),.29f+i%3*.12f,1.1f+.35f*(i%4),
                    new[]{"9D83CF","62BBBF","C394AC"}[i%3]);
            Building("Basalt Portal",19,35,-25,.82f); Building("Temple Gate",0,63,175,.82f);
            Building("Pilgrim Pagoda",-12,52,34,.76f);
            Building("Lunar Apothecary",-24,24,8,1.02f); Building("Temple Gate",-23,27,180,.57f);
            Building("Tea Booth",-24,46,173,.85f); Building("Dye Workshop",-41,39,12,.84f);
            Building("Pilgrim Pagoda",-41,16,15,.79f); Building("Temple Gate",-42,13,8,.61f);
            Building("Garden Bell",-39,8,5,.77f); Building("Market Shop",-63,7,72,.75f);
            Building("Stone Lantern",-54,-6,39,.8f); Building("Garden Bell",-62,-3,80,.64f);
            TourFlowerField(-40,-15);
            Building("Tea Booth",-35,-15,40,.72f);
            BuildTourDistrictDetails(Elevation);
            TourEcotones(Elevation,Clearance,RiverZ);
            // Deterministic plant patches; avoid every real movement segment and building bounds.
            var rng=new System.Random(87113);
            for(int i=0;i<1800;i++)
            {
                float x=(float)rng.NextDouble()*157-77,z=(float)rng.NextDouble()*135-62;
                float h=Elevation(x,z);
                if(h<-.32f || Clearance(x,z)<4.8f || PlotOverlap(plots,new Vector3(x,h,z),2.4f)) continue;
                if(Mathf.Abs(x+40)<6 && Mathf.Abs(z+15)<5 || Mathf.Abs(x-39)<5 && Mathf.Abs(z-25)<5)continue;
                if(Mathf.PerlinNoise(x*.068f+2,z*.067f+16)<.49f)continue;
                bool bamboo=x<-13 && z>22 && z<50;
                string species=bamboo?"Bamboo":x<-28 && z<0 && i%3!=0?"Cherry":h>2||i%4==0?"Pine":"Broadleaf";
                Building(species,x,z,i*71,.79f+(float)rng.NextDouble()*.58f);
            }
            if(pos.Length>=84) BuildTourCavern(pos[72]);
            if(pos.Length>=96) BuildTourNether(pos[84]);
        }

        // A district is a small collection of meshes grouped by pigment. Props share geometry
        // submissions while each neighbourhood keeps its own world-space bounds for culling.
        private sealed class PaperDistrict
        {
            private readonly QuickWorld world;
            private readonly string title;
            private readonly Vector3 origin;
            private readonly Dictionary<string,(List<Vector3> points,List<int> indices)> inks =
                new Dictionary<string,(List<Vector3>,List<int>)>();
            public PaperDistrict(QuickWorld world,string title,float x,float z,float level=-.18f)
            {
                this.world=world; this.title=title; origin=new Vector3(x,level,z);
            }
            public void Quad(string ink,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                if(!inks.TryGetValue(ink,out var buffer))
                    inks.Add(ink,buffer=(new List<Vector3>(),new List<int>()));
                int i=buffer.points.Count;
                buffer.points.Add(a);buffer.points.Add(b);buffer.points.Add(c);buffer.points.Add(d);
                buffer.indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            // Closed tapered rods carry beams, timber joints, tree branches and stone pillars.
            public void Beam(Vector3 a,Vector3 b,float r,float tip,string ink,int sides=7)
            {
                var up=(b-a).normalized;
                var right=Vector3.Cross(up,Mathf.Abs(up.y)<.88f?Vector3.up:Vector3.forward).normalized;
                var across=Vector3.Cross(up,right);
                for(int i=0;i<sides;i++)
                {
                    float t=i*Mathf.PI*2/sides,u=(i+1)*Mathf.PI*2/sides;
                    var n=right*Mathf.Cos(t)+across*Mathf.Sin(t);
                    var m=right*Mathf.Cos(u)+across*Mathf.Sin(u);
                    Quad(ink,a+n*r,a+m*r,b+m*tip,b+n*tip);
                    Quad(ink,b,b+n*tip,b+m*tip,b);
                    Quad(ink,a,a+m*r,a+n*r,a);
                }
            }
            public void Slab(float x,float y,float z,float w,float h,float d,string ink)
            {
                var a=new Vector3(x-w/2,y,z-d/2);var b=a+Vector3.right*w;
                var c=b+Vector3.forward*d;var e=a+Vector3.forward*d; var top=Vector3.up*h;
                Quad(ink,a+top,e+top,c+top,b+top);
                Quad(ink,a,a+top,b+top,b);Quad(ink,b,b+top,c+top,c);
                Quad(ink,c,c+top,e+top,e);Quad(ink,e,e+top,a+top,a);
            }
            public void Oval(float x,float y,float z,float rx,float rz,float height,string ink,int sides=20)
            {
                var center=new Vector3(x,y,z); var cap=Vector3.up*height;
                for(int i=0;i<sides;i++)
                {
                    float t=i*Mathf.PI*2/sides,u=(i+1)*Mathf.PI*2/sides;
                    var a=center+new Vector3(rx*Mathf.Cos(t),0,rz*Mathf.Sin(t));
                    var b=center+new Vector3(rx*Mathf.Cos(u),0,rz*Mathf.Sin(u));
                    Quad(ink,center+cap,b+cap,a+cap,center+cap);
                    Quad(ink,a,a+cap,b+cap,b);
                }
            }
            public void Finish()
            {
                foreach(var pair in inks){
                    var go=world.Surface(title,pair.Value.points,pair.Value.indices,world.Ink(pair.Key));
                    go.transform.position=origin;
                }
            }
        }

        private void BuildTourDistrictDetails(Func<float,float,float> level)
        {
            PaperDistrict Plot(string name,float x,float z,float w,float d)
            {
                plots.Add(new Bounds(new Vector3(x,0,z),new Vector3(w,6,d)));
                return new PaperDistrict(this,name,x,z,level(x,z));
            }
            // A millrace feeds the irrigation grid and returns to the village river.
            var village=Plot("人里 · 水渠与染场",-6,-10,19,10);
            village.Slab(6,0,0,2,.29f,12,"947D68");
            village.Slab(6,.29f,0,1.45f,.05f,12,"7BA8A6");
            village.Slab(0,.02f,-3.4f,13,.23f,1.2f,"A59377");
            village.Slab(0,.25f,-3.4f,12.8f,.035f,.75f,"87B8AE");
            for(int row=0;row<2;row++){
                float z=-.3f+row*2.6f;
                village.Beam(new Vector3(-7,0,z),new Vector3(-7,2.1f,z),.11f,.1f,"735441");
                village.Beam(new Vector3(1,0,z),new Vector3(1,2.1f,z),.11f,.1f,"735441");
                village.Beam(new Vector3(-7,2,z),new Vector3(1,2,z),.095f,.095f,"AA8861");
                for(int i=0;i<5;i++)
                    village.Slab(-6.3f+1.5f*i,.64f,z,1.27f,1.36f,.08f,(i+row)%2==0?"65879C":"C58C80");
            }
            village.Slab(6,.36f,.8f,3,.2f,1.6f,"9B7755");village.Finish();

            var forest=Plot("森林 · 菌床与采集架",33,-34,11,9);
            for(int i=0;i<4;i++){
                float x=-4+i*2.2f;
                forest.Beam(new Vector3(x,.3f,-3),new Vector3(x+.5f,.31f,2.8f),.34f,.29f,"6A5748");
                for(int j=0;j<5;j++){
                    var p=new Vector3(x+.27f*Mathf.Cos(i+j),.52f,-2.7f+j*1.13f);
                    float h=.35f+.17f*((i+j)%3);
                    forest.Beam(p,p+Vector3.up*h,.1f,.085f,"DECAA6");
                    forest.Beam(p+Vector3.up*(h-.07f),p+Vector3.up*(h+.26f),.43f,.12f,(i+j)%3==0?"A86859":"9275A3",9);
                }
            }
            forest.Finish();
            // Formal garden parterres follow the front of the Scarlet mansion.
            var roses=Plot("红魔馆 · 喷泉与蔷薇庭",69,18,14,10);
            roses.Slab(0,0,0,13,.25f,9,"CEC1AE");
            for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){
                float x=side*4.3f,z=end*2.65f;
                roses.Slab(x,.25f,z,3.2f,.49f,2.25f,"526951");
                for(int i=0;i<7;i++)roses.Oval(x+Mathf.Cos(i)*1.1f,.74f,z+.69f*Mathf.Sin(i),.19f,.19f,.13f,"AE596B",7);
            }
            roses.Oval(0,.26f,0,2.4f,2.3f,.35f,"A99B93");roses.Oval(0,.61f,0,2.05f,1.95f,.04f,"8FBAB9");
            roses.Beam(Vector3.up*.65f,Vector3.up*1.8f,.45f,.22f,"BAAC9C");
            roses.Beam(Vector3.up*1.55f,Vector3.up*1.86f,.3f,.94f,"D9C6B1",12);
            roses.Beam(Vector3.up*1.86f,Vector3.up*2.52f,.19f,.09f,"C4DEDC");roses.Finish();

            var mountain=Plot("河童 · 输水木槽",49,25,10,14);
            for(int i=0;i<6;i++){
                float z=-5+i*2;
                for(int side=-1;side<=1;side+=2)
                    mountain.Beam(new Vector3(side*.95f,0,z),new Vector3(side*.63f,2.2f+i*.18f,z),.15f,.12f,"786951");
                mountain.Slab(0,2.16f+i*.18f,z,1.62f,.21f,2.05f,"8C795D");
                mountain.Slab(0,2.37f+i*.18f,z,1.18f,.04f,2.02f,"8FCAC1");
                for(int side=-1;side<=1;side+=2)
                    mountain.Slab(side*.74f,2.35f+i*.18f,z,.13f,.24f,2.05f,"8C795D");
            }
            mountain.Finish();
            var bamboo=Plot("永远亭 · 晾药圃",-33,24,8,7);
            for(int i=0;i<3;i++){
                float x=-2.5f+i*2.5f;
                bamboo.Slab(x,0,0,1.9f,.3f,5.8f,"92765C");
                for(int j=0;j<6;j++)bamboo.Oval(x,.3f,-2.1f+j*.84f,.72f,.31f,.18f,j%2==0?"859965":"9CA783",8);
            }
            for(int i=0;i<7;i++)bamboo.Beam(new Vector3(-3+i,0,3.15f),new Vector3(-3+i,1.25f,3.15f),.08f,.07f,"B4AE77");
            bamboo.Slab(0,.86f,3.15f,6.5f,.12f,.13f,"9B9669");bamboo.Finish();

            var temple=Plot("命莲寺 · 白砂枯山水",-34,14,9,9);
            temple.Slab(0,.02f,0,8,.24f,6.9f,"DFD3B0");
            for(int i=0;i<4;i++){
                float x=-2.75f+i*1.67f;
                temple.Beam(new Vector3(x,.27f,-.3f+Mathf.Sin(i)),new Vector3(x+.35f,1.1f+.39f*(i%2),.25f+Mathf.Sin(i)),.65f,.42f,"77817A",5);
            }
            for(int i=0;i<5;i++)temple.Slab(0,.26f,-3+i*.31f,7.2f,.05f,.08f,"C6BB9B");
            temple.Finish();
            var sanctuary=Plot("圣域 · 石座与参拜阶地",4,40,13,8);
            for(int i=0;i<4;i++)sanctuary.Slab(0,i*.29f,i*.55f,8-i*.75f,.3f,4.1f-i*.25f,"A79F8F");
            for(int side=-1;side<=1;side+=2){
                sanctuary.Beam(new Vector3(side*2.4f,1.18f,1),new Vector3(side*2.15f,3.3f,1),.46f,.29f,"7F887C",5);
                sanctuary.Beam(new Vector3(side*2.2f,2.8f,1),new Vector3(0,2.4f,1),.10f,.13f,"C5AB71");
            }
            sanctuary.Finish();
        }

        private void BuildOldCapitalIndustry(Vector3 origin)
        {
            float x=origin.x,z=origin.z;
            var district=new PaperDistrict(this,"旧都 · 热水分配所",x,z);
            // The return conduit and its copper collars connect the boiler room to the baths.
            var intake=new Vector3(17,1,8); var elbow=new Vector3(20,1,8);
            var riser=new Vector3(20,2.4f,18);
            district.Beam(intake,elbow,.31f,.31f,"A37554",10);
            district.Beam(elbow,new Vector3(20,1,18),.31f,.31f,"A37554",10);
            district.Beam(new Vector3(20,1,18),riser,.31f,.31f,"A37554",10);
            for(int i=0;i<5;i++){
                float p=9+i*2;
                district.Beam(new Vector3(20,1,p),new Vector3(20,1,p+.16f),.39f,.39f,"D19B64",10);
            }
            for(int i=0;i<2;i++){
                float px=16+i*3.7f;
                district.Beam(new Vector3(px,0,18),new Vector3(px,3.3f,18),1.3f,1.22f,"716F76",12);
                district.Beam(new Vector3(px,3.3f,18),new Vector3(px,3.83f,18),1.22f,.54f,"B58A68",12);
                district.Beam(new Vector3(px,3.83f,18),new Vector3(px,5.12f,18),.32f,.32f,"72594E");
                district.Slab(px,.65f,16.75f,1.2f,.82f,.14f,"ED9E59");
                for(int bar=0;bar<4;bar++)district.Slab(px-.48f+bar*.32f,.65f,16.63f,.11f,.82f,.1f,"5D5155");
            }
            // A pavillion screens the bath without roofing over the water surface.
            for(int i=0;i<9;i++)district.Slab(11.8f+i*.73f,.06f,4,.65f,1.44f,.18f,"9B795F");
            district.Slab(14.65f,1.5f,4,6.85f,.18f,.36f,"67595A");
            district.Slab(13,.04f,6.3f,1.1f,.27f,3.4f,"AB886B");
            // Covered lantern street leading down to the merchant row.
            for(int i=0;i<3;i++){
                float p=3+i*6;
                district.Beam(new Vector3(p,0,-3.6f),new Vector3(p,2.9f,-3.6f),.13f,.105f,"775647");
                if(i==2)break;
                district.Beam(new Vector3(p,2.82f,-3.6f),new Vector3(p+6,2.82f,-3.6f),.06f,.06f,"775647");
                for(int j=0;j<3;j++){
                    var lamp=new Vector3(p+1+j*1.8f,2,-3.6f);
                    district.Beam(lamp,lamp+Vector3.up*.69f,.29f,.31f,"EAB16D",9);
                    district.Beam(lamp+Vector3.up*.66f,lamp+Vector3.up*.82f,.32f,.14f,"814F45",9);
                }
            }
            district.Finish();
        }

        private void TourEcotones(Func<float,float,float> height,Func<float,float,float> clearance,Func<float,float> river)
        {
            var art=new PaperDistrict(this,"八区 · 田畦、林床与岸滩",0,0,0);
            Vector3 Point(float x,float z,float bias) => new Vector3(x,height(x,z)+bias,z);
            // Curving rows follow the slope. Each terrace has flooded paddies, a warm clay
            // bank, and broken lines of new rice; rows narrow into rounded points at each end.
            void Paddy(float x,float z,float width,float depth,int rows,float bend){
                for(int j=0;j<rows;j++)for(int i=0;i<22;i++){
                    Vector3 Field(float u,float row,float y){
                        float spread=Mathf.Sin(u*Mathf.PI)*.34f+.64f;
                        float xx=x+(u-.5f)*width;
                        float zz=z+Mathf.Sin(u*3.4f+.3f)*bend+(row/rows-.5f)*depth*spread;
                        return Point(xx,zz,y);
                    }
                    float a=i/22f,b=(i+1)/22f;
                    if(clearance(Field(a,j,0).x,Field(a,j,0).z)<2.65f)continue;
                    void Band(float lo,float hi,float y,string ink){
                        art.Quad(ink,Field(a,j+lo,y),Field(a,j+hi,y),Field(b,j+hi,y),Field(b,j+lo,y));
                    }
                    Band(0,1,.095f,"A7966F");Band(.12f,.91f,.11f,j%3==0?"99B7A1":"A8BC9A");
                    if(i%6!=0){Band(.28f,.36f,.14f,"789663");Band(.62f,.71f,.14f,"89A66D");}
                }
                plots.Add(new Bounds(new Vector3(x,0,z+bend*.5f),new Vector3(width,4,depth+Mathf.Abs(bend))));
            }
            Paddy(-26,-20,20,11,7,2.7f);Paddy(-21,-8.8f,16,6.1f,4,-2.1f);
            Paddy(-1,-58,24,10,6,2.3f);
            // Connected forest floor patches read as woodland from above. Trees gather on
            // the outside shoulder rather than in the centre of each fairy ring.
            void Grove(float x,float z,float rx,float rz,int count,string tree,string dark,string light,float phase){
                Vector3 Curve(float t,float r){
                    float a=t*2*Mathf.PI;
                    float edge=1+.12f*Mathf.Cos(3*a+phase)+.08f*Mathf.Sin(5*a-phase);
                    return Point(x+rx*r*edge*Mathf.Cos(a),z+rz*r*edge*Mathf.Sin(a),.12f);
                }
                for(int i=0;i<30;i++){
                    float t=i/30f,u=(i+1)/30f;
                    for(int j=0;j<5;j++){
                        float r=j/5f,s=(j+1)/5f;
                        var a=Curve(t,r);var b=Curve(u,r);var c=Curve(u,s);var e=Curve(t,s);
                        if(clearance(c.x,c.z)<2.6f||clearance(e.x,e.z)<2.6f||clearance(b.x,b.z)<2.6f
                            || Mathf.Min(a.y,b.y,c.y,e.y)<-.26f)continue;
                        art.Quad(j==4?light:dark,a,b,c,e);
                    }
                }
                for(int i=0;i<count;i++){
                    float t=i/(float)count;
                    var p=Curve(t, .73f+.13f*Mathf.Sin(i*2+phase));
                    if(clearance(p.x,p.z)>5.2f&&p.y>-.25f&&!PlotOverlap(plots,p,1.3f))
                        Place(tree,p.x,p.z,i*51,1.1f+.22f*Mathf.Sin(i*1.8f),height(p.x,p.z));
                }
            }
            Grove(49,-36,15,6,12,"Pine","829566","A2AE78",1.6f);
            Grove(59,-11,7,7,8,"Broadleaf","8EA67A","A8B583",.2f);
            Grove(3,27,13,8.4f,14,"Broadleaf","94A978","ACBB89",2.7f);
            Grove(-32,44,14,6.2f,15,"Bamboo","8B9E73","A9B688",1.3f);
            Grove(13,65,15,6,13,"Pine","8B9E77","ADBB8B",3.1f);
            Grove(-63,21,8,9,11,"Cherry","A5B082","C0BE91",.9f);
            // Reed and shingle shelves trace both banks of the actual river spline.
            for(int bank=-1;bank<=1;bank+=2)for(int i=0;i<68;i++){
                float x=-32+i*.93f;
                float z=river(x)+bank*(2.6f+.7f*Mathf.Sin(i*.24f));
                var p=Point(x,z,.08f);
                if(p.y<-.71f||clearance(x,z)<3.4f||PlotOverlap(plots,p,.48f))continue;
                var v=Point(x+.65f,z+.23f,.1f);
                if(i%6<3){
                    for(int j=0;j<4;j++) {
                        var basePoint=p+new Vector3(j*.16f,0,Mathf.Sin(j)*.24f);
                        var tip=basePoint+new Vector3(.14f,.41f+.23f*(j%2),.12f*bank);
                        art.Quad("869F76",basePoint,tip,tip,basePoint+Vector3.right*.11f);
                        art.Beam(tip-Vector3.up*.17f,tip+Vector3.up*.07f,.046f,.033f,"AB9372",5);
                    }
                }else art.Oval(v.x,v.y,v.z,.68f,.34f,.15f,"AAB4A0",8);
            }
            art.Finish();
        }

        // Lift successive contours around an asymmetric outline. A narrow band at the
        // foot gives cut-paper cliffs an exposed face and the planted interior a soft crown.
        private static void TourKnoll(PaperDistrict d,float x,float z,float rx,float rz,float h,float seed,
            string crown,string flank,string cut,float baseY=0)
        {
            const int count=24;
            Vector3 Ring(int i,float ring,float y){
                float a=i*Mathf.PI*2/count;
                float r=1+.09f*Mathf.Sin(3*a+seed)+.075f*Mathf.Cos(5*a-seed);
                return new Vector3(x+rx*ring*r*Mathf.Cos(a)+.13f*rx*(1-ring),
                    baseY+y,z+rz*ring*r*Mathf.Sin(a));
            }
            for(int i=0;i<count;i++){
                Vector3 a=Ring(i,1,0),b=Ring(i+1,1,0);
                Vector3 c=Ring(i,.86f,.41f*h),e=Ring(i+1,.86f,.41f*h);
                Vector3 f=Ring(i,.54f,.88f*h),g=Ring(i+1,.54f,.88f*h);
                Vector3 top=Ring(i,0,h);
                d.Quad(cut,a,c,e,b);d.Quad(flank,c,f,g,e);d.Quad(crown,f,top,top,g);
            }
        }

        private void NetherGardens(PaperDistrict ground,float worldX,float worldZ)
        {
            // Break the coast into stepped, scalloped rock shelves. The continuous level
            // interior carries the 8m paths. Tall landforms only sit behind the travel ring.
            const int sectors=80;
            Vector3 Coast(int i,float radius,float y){
                float a=i*Mathf.PI*2/sectors;
                float lobes=1+.06f*Mathf.Sin(3*a+.3f)+.058f*Mathf.Cos(5*a)+.031f*Mathf.Sin(11*a+.8f);
                return new Vector3(12+33*radius*lobes*Mathf.Cos(a),y,12+30*radius*lobes*Mathf.Sin(a));
            }
            for(int i=0;i<sectors;i++){
                float depth=-4.8f-1.45f*Mathf.Cos(i*.46f);
                float nextDepth=-4.8f-1.45f*Mathf.Cos((i+1)*.46f);
                var a=Coast(i,1,0);var b=Coast(i+1,1,0);
                var c=Coast(i,1.025f,-1.4f);var e=Coast(i+1,1.025f,-1.4f);
                var f=Coast(i,.91f,depth);var g=Coast(i+1,.91f,nextDepth);
                ground.Quad("ADB79C",new Vector3(12,0,12),b,a,new Vector3(12,0,12));
                ground.Quad("899784",a,b,e,c);
                ground.Quad(i%5<2?"9E99AC":"9390A1",c,e,g,f);
            }
            // A spring rises at the mossy rock and sweeps across the inner courtyard.
            Vector3 Water(float t,float edge,float y){
                float z=2.4f+t*19.1f;
                float x=10.5f+3.6f*Mathf.Sin(t*8-.8f)+2*t;
                float breadth=(.28f+1.85f*Mathf.Pow(Mathf.Sin(Mathf.PI*t),.65f))*(1+.4f*Mathf.Sin(t*9));
                return new Vector3(x+edge*breadth,y,z);
            }
            for(int i=0;i<36;i++){
                float a=i/36f,b=(i+1)/36f;
                ground.Quad("BAAF9D",Water(a,-1.35f,.08f),Water(b,-1.35f,.08f),Water(b,1.35f,.08f),Water(a,1.35f,.08f));
                ground.Quad("81AFAC",Water(a,-1,.09f),Water(b,-1,.09f),Water(b,1,.09f),Water(a,1,.09f));
                if(i%7<3)ground.Quad("C4DCD2",Water(a,.43f,.096f),Water(b,.43f,.096f),Water(b,.49f,.096f),Water(a,.49f,.096f));
            }
            void Bank(float x,float z,float rx,float rz,float h,float seed){
                TourKnoll(ground,x,z,rx,rz,h,seed,"B6C29C","99AF8B","8F9D88");
            }
            Bank(5.3f,7.4f,2.8f,4.3f,1.35f,.4f);
            Bank(6.5f,17.8f,3.2f,3.6f,1.5f,2);
            Bank(18.7f,8.3f,2.7f,5,1.7f,1.3f);
            Bank(17.9f,18.4f,3.15f,2.2f,1.3f,.7f);
            Bank(-9.3f,1,5.8f,6.6f,2.8f,3);
            Bank(-8.6f,25.2f,5.8f,5.3f,3.6f,1);
            Bank(3,34.1f,8.2f,5.1f,3.9f,.1f);
            Bank(18.8f,35.2f,7,4.1f,3.1f,2.5f);
            Bank(33,26.6f,4.6f,4,3.2f,.6f);
            Bank(28.5f,-5.4f,6.8f,4.2f,1.7f,.2f);
            // Garden path connects the bridge to the stony bank and the veranda.
            for(int i=0;i<18;i++){
                float t=i/17f;
                ground.Oval(3.3f+17*t,.105f,12.2f+Mathf.Sin(t*6)*1.2f,.51f,.36f,.10f,"D7D1C0",7);
            }
            for(int i=0;i<8;i++){
                float xx=10+i*.33f;
                ground.Slab(xx,.24f+.12f*Mathf.Sin(i*Mathf.PI/7),11.7f,.33f,.16f,1.45f,"A87D70");
            }
            void Sakura(float x,float z,float size,float y){
                Place("Cherry",worldX+x,worldZ+z,x*23,size,y-.18f);
            }
            Sakura(5.5f,7.3f,.74f,1.35f);Sakura(7.2f,18.2f,.65f,1.45f);
            Sakura(19.1f,8.6f,.87f,1.6f);Sakura(18.3f,18.5f,.63f,1.27f);
            Sakura(-8.6f,1.1f,1.45f,2.7f);Sakura(-9,24.7f,1.1f,3.4f);
            Sakura(2.6f,34,1.3f,3.8f);Sakura(7.3f,33.2f,.84f,2.9f);
            Sakura(18.8f,35,1.2f,3);Sakura(33,26.6f,1.12f,3.1f);
            // Pale gravel inside the palace estate, with a rock garden at the north end.
            ground.Slab(30.9f,.01f,11.2f,10.1f,.12f,24.4f,"D1C9B9");
            for(int i=0;i<4;i++){
                float xx=29+i*1.35f;
                TourKnoll(ground,xx,21.4f+Mathf.Sin(i),1.03f,.71f,.59f+.24f*(i%3),i,"AEA9AB","97959B","868894",.15f);
            }
            // A sinuous approach and flowering verge contour the lower orchard.
            for(int i=0;i<24;i++){
                float t=i/24f,u=(i+1)/24f;
                Vector3 Verge(float s,float side){
                    return new Vector3(2+21*s,.035f,-3.65f-.95f*Mathf.Sin(s*7)+side*.75f);
                }
                ground.Quad("D7CCB9",Verge(t,-1),Verge(t,1),Verge(u,1),Verge(u,-1));
            }
            // Mid-distance cloud banks reveal the height drop behind the tree and east ridge.
            for(int i=0;i<8;i++){
                float a=.18f+i*.39f;
                float xx=12+40*Mathf.Cos(a),zz=12+35*Mathf.Sin(a);
                TourKnoll(ground,xx,zz,5.5f+(i%3)*1.4f,3.6f+(i%2),1.1f,i,
                    "E9E3E3","D6D5DD","B9BDCF",-5.4f+i%3*.56f);
            }
        }

        private void BuildTourNether(Vector3 origin)
        {
            float x=origin.x,z=origin.z;
            var ground=new PaperDistrict(this,"冥界 · 云上石庭",x,z,-.18f);
            NetherGardens(ground,x,z);
            // N00 stair: steps rise away from the playable level onto the lantern terrace.
            for(int i=0;i<12;i++){
                float p=-3-i*.56f;
                ground.Slab(0,0,p,4.4f,.16f*(i+1),.57f,"C4BFC7");
                for(int side=-1;side<=1;side+=2)ground.Slab(side*2.26f,0,p,.34f,.16f*(i+1)+.3f,.57f,"9C9BA9");
            }
            ground.Slab(0,0,-10.15f,7,1.92f,2.8f,"BCB9C1");
            Place("Temple Gate",x,z-10.15f,0,.72f,1.74f);
            Place("Tea Booth",x+9,z-5.5f,180,.92f,-.18f);
            for(int i=0;i<3;i++)for(int side=-1;side<=1;side+=2)
                Place("Stone Lantern",x+side*2.85f,z-3.1f-i*2.8f,0,.66f,-.18f+.47f*i);
            // Hakugyokurou's veranda, twin wings and roofed garden corridor face the pond.
            ground.Slab(32,0,10,10,.65f,15,"C4BDB4");
            Place("Summit Sanctuary",x+33,z+10,90,1.05f,.47f);
            for(int end=-1;end<=1;end+=2){
                Place("Lunar Apothecary",x+31.5f,z+10+end*6.5f,90,.7f,.47f);
                ground.Slab(28.1f,.65f,10+end*4,.97f,.34f,7.8f,"B18B77");
            }
            for(int i=0;i<9;i++){
                float p=3.1f+i*1.75f;
                ground.Slab(27.8f,.98f,p,.12f,.65f,.13f,"AC7E70");
            }
            ground.Slab(27.8f,1.58f,10,.14f,.13f,14.2f,"AC7E70");
            Place("Temple Gate",x+28.9f,z+10,90,.53f,.47f);
            Place("Tea Booth",x+13,z+30,5,.87f,-.18f);
            Place("Market Shop",x-6,z+16,82,.77f,-.18f);
            for(int i=0;i<4;i++) {
                float px=11+i*3.6f;
                Place("Cherry",x+px,z-6.4f-(i%2)*2.6f,i*31,.74f+.09f*(i%2),-.18f);
            }
            Place("Cherry",x-4.6f,z+5.5f,32,.9f,-.18f);
            Place("Cherry",x-5.8f,z+23.6f,-16,.85f,-.18f);
            Place("Garden Bell",x+2.5f,z+28.5f,0,.77f,-.18f);
            ground.Finish();

            // The sealed Saigyou Ayakashi is a single gnarled, mostly bare tree. Blossoming
            // orchard trees elsewhere contrast with its braided roots and long tapering limbs.
            var tree=new PaperDistrict(this,"西行妖 · 古樱封印",x+26,z+30);
            tree.Oval(0,0,0,5.4f,3.7f,.25f,"9D997E",24);
            tree.Oval(0,.25f,0,4.95f,3.25f,.13f,"A7AC89",24);
            var fork=new Vector3(-.52f,4.4f,.1f);
            tree.Beam(new Vector3(.42f,.37f,-.15f),fork,1.25f,.96f,"705A62",11);
            tree.Beam(fork,new Vector3(.65f,7,.32f),.97f,.45f,"826570",10);
            for(int i=0;i<9;i++) {
                float a=i*2.39996f;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var root=dir*(3.1f+.46f*(i%3))+Vector3.up*.39f;
                tree.Beam(root,Vector3.up*.8f,.08f,.72f,"746166",7);
                var start=i%2==0?fork:new Vector3(.47f,6.6f,.28f);
                var elbow=start+dir*(2.45f+.34f*(i%3))+Vector3.up*(1.2f+.3f*(i%4));
                var tip=elbow+dir*(1.2f+.31f*(i%3))+Vector3.up*(.85f+.42f*(i%2));
                tree.Beam(start,elbow,.48f,.28f,"826570",8);
                tree.Beam(elbow,tip,.29f,.07f,"947682");
                var twig=elbow+Vector3.Cross(dir,Vector3.up)*(i%2==0?1.4f:-1.2f)+Vector3.up*1.8f;
                tree.Beam(elbow,twig,.18f,.035f,"947682");
                tree.Oval(tip.x,tip.y,tip.z,.55f,.43f,.27f,"C79EAA",7);
            }
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI*.25f,b=(i+1)*Mathf.PI*.25f;
                var post=new Vector3(Mathf.Cos(a)*4.45f,1.24f,Mathf.Sin(a)*2.98f);
                var next=new Vector3(Mathf.Cos(b)*4.45f,1.24f,Mathf.Sin(b)*2.98f);
                var middle=(post+next)*.5f-Vector3.up*.25f;
                tree.Beam(post-Vector3.up,post+Vector3.up*.14f,.095f,.09f,"877661");
                tree.Beam(post,middle,.065f,.05f,"C2A879");
                tree.Beam(middle,next,.05f,.065f,"C2A879");
                tree.Slab(middle.x,middle.y-.40f,middle.z,.21f,.38f,.07f,"EDE2CD");
            }
            tree.Finish();
        }

        private void TourCrystal(float x,float z,float radius,float height,string pigment)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int i=0;i<5;i++){
                float a=i*Mathf.PI*.4f,b=(i+1)*Mathf.PI*.4f;
                var first=new Vector3(x+radius*Mathf.Cos(a),height*.56f,z+radius*Mathf.Sin(a));
                var second=new Vector3(x+radius*Mathf.Cos(b),height*.56f,z+radius*Mathf.Sin(b));
                int n=vertices.Count;
                vertices.Add(first);vertices.Add(second);vertices.Add(new Vector3(x+.23f*radius,height,z));vertices.Add(new Vector3(x,-.18f,z));
                triangles.AddRange(new[]{n+2,n+1,n,n+3,n,n+1});
            }
            Surface("虹彩矿晶",vertices,triangles,Ink(pigment));
        }

        private void TourFlowerField(float cx,float cz)
        {
            var stems=new List<Vector3>();var stemFaces=new List<int>();var petals=new List<Vector3>();
            var faces=new List<int>();var seeds=new List<Vector3>();var seedFaces=new List<int>();
            for(int row=0;row<6;row++)for(int col=0;col<10;col++)
            {
                float x=cx+(col-4.5f)*.67f+Mathf.Sin(col*3+row)*.15f,z=cz+(row-2.5f)*.71f;
                float h=.8f+.33f*Mathf.Sin(x+z);
                var center=new Vector3(x,h,z);int n=stems.Count;
                stems.Add(new Vector3(x-.06f,-.18f,z));stems.Add(center);stems.Add(new Vector3(x+.06f,-.18f,z));
                stems.Add(center+new Vector3(.28f,-.25f,0));stems.Add(center+Vector3.down*.47f);
                stemFaces.AddRange(new[]{n,n+1,n+2,n+2,n+1,n,n+1,n+3,n+4,n+4,n+3,n+1});
                n=seeds.Count;seeds.Add(center-Vector3.forward*.03f);
                for(int k=0;k<10;k++)
                {
                    float a=k*Mathf.PI*.2f;
                    Vector3 dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    var tangent=new Vector3(-dir.y,dir.x,0);
                    seeds.Add(center+dir*.13f-Vector3.forward*.03f);
                    seedFaces.AddRange(new[]{n,n+1+(k+1)%10,n+1+k});
                    int p=petals.Count;
                    petals.Add(center+dir*.05f+tangent*.06f);petals.Add(center+dir*.295f);
                    petals.Add(center+dir*.05f-tangent*.06f);faces.AddRange(new[]{p,p+1,p+2,p+2,p+1,p});
                }
            }
            Surface("太阳花田 · 茎叶",stems,stemFaces,Ink("597842"));
            Surface("向日葵花瓣",petals,faces,Ink("FFD342"));Surface("花盘",seeds,seedFaces,Ink("805837"));
        }

        private void BuildTourCavern(Vector3 origin)
        {
            float x=origin.x,z=origin.z;
            Box("旧地狱 · 玄武岩盆地",x+12,-.8f,z+12,71,1.25f,68,"716572");
            Place("Basalt Portal",x-4,z-4,18,1.03f,-.18f);
            Place("Market Shop",x+6,z-6,177,.79f,-.18f);Place("Tea Booth",x+15,z-6,172,.84f,-.18f);
            Place("Dye Workshop",x+29,z+20,-86,.92f,-.18f);
            Place("Hakurei Hall",x+32,z+5,-87,1.07f,-.18f);Place("Clock Pavilion",x+33,z+11,-89,.70f,-.18f);
            Place("Garden Bell",x-6,z+12,90,.89f,-.18f);Place("Stone Lantern",x-4,z+8,0,1,-.18f);
            for(int i=0;i<11;i++){
                float t=i/10f;
                Solid("灼热遗址 · 熔岩池",PrimitiveType.Sphere,new Vector3(x+5+t*13,.02f,z+9+Mathf.Sin(t*6)*2),
                    new Vector3(4,.25f,2.75f),"DE734C");
                if(i%2==0) TourCrystal(x+6+t*11,z+14+Mathf.Sin(i),.44f,2.0f+i%3,"AE729B");
            }
            Solid("旧都露天温泉 · 石岸",PrimitiveType.Cylinder,new Vector3(x+16,.1f,z+6),new Vector3(5.5f,.3f,3.8f),"554B56");
            Solid("温泉水面",PrimitiveType.Cylinder,new Vector3(x+16,.44f,z+6),new Vector3(4.95f,.06f,3.2f),"82BFBC");
            BuildOldCapitalIndustry(origin);
            // Central cavern crystals and a jagged distant wall leave all twelve movement edges free.
            for(int i=0;i<38;i++){
                float a=i*Mathf.PI*2/38;
                float xx=x+12+33*Mathf.Cos(a),zz=z+12+29*Mathf.Sin(a);
                var cliff=new List<Vector3>();var faces=new List<int>();
                for(int k=0;k<7;k++){
                    float angle=k*Mathf.PI*2/7+.11f*i,dx=Mathf.Cos(angle),dz=Mathf.Sin(angle);
                    cliff.Add(new Vector3(xx+4.5f*dx,-.6f,zz+3.9f*dz));
                    cliff.Add(new Vector3(xx+3.7f*dx,2.7f+i%3,zz+2.8f*dz));
                    cliff.Add(new Vector3(xx+1.9f*dx+1,5+i%5+.7f*dx,zz+1.7f*dz));
                    int n=k*3,m=(k+1)%7*3;
                    faces.AddRange(new[]{n,n+1,m,m,n+1,m+1,n+1,n+2,m+1,m+1,n+2,m+2});
                    if(k>0 && k<6)faces.AddRange(new[]{2,m+2,n+2});
                }
                var stone=Surface("洞窟岩壁",cliff,faces,Ink(i%3==0?"685B70":"524856"));
                scenery.Add(stone.GetComponent<Renderer>());
            }
        }
    }
}


