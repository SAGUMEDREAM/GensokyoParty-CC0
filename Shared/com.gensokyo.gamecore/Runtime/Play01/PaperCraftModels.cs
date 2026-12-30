// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GP.Play01
{
    // Editable source for the imported district meshes. The origin of each model is at ground level.
    public static class PaperCraftModels
    {
        public static readonly Color32[] Palette = {
            new Color32(155,151,134,255), new Color32(208,197,166,255), new Color32(105,68,42,255),
            new Color32(171,117,69,255), new Color32(237,219,181,255), new Color32(170,50,41,255),
            new Color32(211,86,60,255), new Color32(39,56,76,255), new Color32(70,93,122,255),
            new Color32(205,159,88,255), new Color32(238,189,105,255), new Color32(45,45,48,255),
            new Color32(112,52,76,255), new Color32(122,153,151,255), new Color32(72,118,83,255),
            new Color32(98,144,96,255), new Color32(128,168,111,255), new Color32(198,120,145,255),
            new Color32(230,164,178,255), new Color32(245,198,195,255), new Color32(46,88,71,255)
        };
        public static readonly string[] Names = {
            "Hakurei Hall", "Hakurei Torii", "Market Shop", "Schoolhouse", "Mill House", "River Bridge",
            "Stone Lantern", "Broadleaf", "Cherry", "Pine", "Bamboo", "Scarlet Manor", "Forest Shop", "Temple Gate"
        };

        public static Mesh Create(string name, out int[] materials)
        {
            var model = new Model();
            switch (name)
            {
                case "Hakurei Hall": Shrine(model); break;
                case "Hakurei Torii": Torii(model); break;
                case "Market Shop": House(model,5.2f,3.8f,2.7f,0); break;
                case "Schoolhouse": House(model,5.6f,4.5f,3.5f,1); break;
                case "Mill House": House(model,4.8f,3.2f,2.7f,2); Wheel(model,WheelHub); break;
                case "Mill Workshop": House(model,4.8f,3.2f,2.7f,2);break;
                case "Mill Rotor": Wheel(model,Vector3.zero);break;
                case "River Bridge": Bridge(model); break;
                case "Stone Lantern": Lantern(model); break;
                case "Broadleaf": Tree(model,0); break;
                case "Cherry": Tree(model,1); break;
                case "Pine": Tree(model,2); break;
                case "Bamboo": Tree(model,3); break;
                case "Scarlet Manor": Manor(model); break;
                case "Forest Shop": House(model,5.4f,4.0f,3.0f,2); break;
                case "Temple Gate": Temple(model); break;
                case "Dye Workshop": DyeHouse(model); break;
                case "Tea Booth": TeaBooth(model); break;
                case "Clock Pavilion": ClockPavilion(model); break;
                case "Summit Sanctuary": SummitSanctuary(model); break;
                case "Pilgrim Pagoda": Pagoda(model); break;
                case "Basalt Portal": BasaltPortal(model); break;
                case "Festival Ema": PrayerRack(model); break;
                case "Rice Granary": Granary(model); break;
                case "Rose Conservatory": Conservatory(model); break;
                case "Marisa Atelier": Atelier(model); break;
                case "Lunar Apothecary": Apothecary(model); break;
                case "Vermilion Crossing": BoardBridge(model); break;
                case "Garden Bell": GardenBell(model); break;
                default: throw new System.ArgumentException(name);
            }
            return model.Finish(name,out materials);
        }

        // Keep the imported mesh catalogue independent of the runtime cutout material.
        public const int CanopySlot=100;
        public static Mesh Grove(string name,out int[] slots,int variant=0)
        {
            var m=new Model();
            GroveTree(m,name=="Cherry"?1:name=="Pine"?2:0,variant);
            return m.Finish(name,out slots);
        }

        private static void GroveTree(Model m,int style,int variant)
        {
            float lean=(variant-1)*.13f;
            var stem=new Vector3(lean,1.05f,.06f);
            var fork=new Vector3(lean*.5f,2.35f,-.04f);
            m.Rod(Vector3.zero,stem,.14f,.10f,2,9);
            m.Rod(stem,fork,.10f,.035f,2,8);
            for(int root=0;root<3;root++){
                float a=root*2.094f+variant;
                m.Rod(new Vector3(Mathf.Cos(a)*.28f,.015f,Mathf.Sin(a)*.28f),stem*.25f,.022f,.075f,2,6);
            }
            int color=style==1?112:style==2?114:110;
            if(style==2){
                m.Rod(fork,new Vector3(lean+.08f,3.22f,-.06f),.042f,.012f,2,7);
                for(int i=0;i<4;i++){
                    float a=i*2.7f+variant*.24f;
                    float reach=i==3?.12f:.76f-i*.13f;
                    var tip=new Vector3(Mathf.Cos(a)*reach+lean,1.54f+i*.57f,Mathf.Sin(a)*reach*.46f);
                    var elbow=Vector3.Lerp(stem+Vector3.up*(i*.42f),tip,.68f)-Vector3.up*.13f;
                    m.Rod(stem+Vector3.up*(i*.42f),elbow,.077f-i*.014f,.038f-i*.007f,2,7);
                    m.Rod(elbow,tip,.038f-i*.007f,.014f,3,6);
                    var radii=new Vector3(1.16f-i*.15f,.30f+i*.025f,.75f-i*.06f);
                    m.PigmentCrown(tip,radii,color,variant*13+i);
                    m.CrownLeaves(tip,radii,color+1,variant*13+i,20);
                    m.EdgeSprays(tip,radii,color+1,variant*13+i,5,false);
                }
                return;
            }
            // Three unequal branch systems, with open underside and small edge sprays.
            for(int i=0;i<3;i++){
                float a=(variant-1)*.22f;
                var offset=i==0?new Vector3(-.24f,2.91f,.14f):i==1?new Vector3(-.92f,2.16f,-.19f):new Vector3(.79f,2.34f,.03f);
                if(style==1){offset.x*=1.14f;offset.y-=i==0?.22f:0;}
                var tip=Quaternion.Euler(0,a*Mathf.Rad2Deg,0)*offset+Vector3.right*lean;
                var elbow=Vector3.Lerp(stem,tip,.60f)+new Vector3(i==1?-.11f:.11f,-.11f,.05f);
                m.Rod(stem,elbow,.12f-i*.018f,.055f,2,8);
                m.Rod(elbow,tip,.055f,.018f,3,7);
                var radii=i==0?new Vector3(1.17f,.77f,1.02f):i==1?new Vector3(.89f,.56f,.84f):new Vector3(1.01f,.64f,.89f);
                if(style==1)radii=new Vector3(radii.x*1.04f,radii.y*.88f,radii.z);
                int seed=variant*17+i*7;
                m.PigmentCrown(tip,radii,color,seed);
                m.CrownLeaves(tip,radii,color+1,seed,24);
                m.EdgeSprays(tip,radii,color+1,seed,5,style==1);
            }
        }

        private static void Chochin(Model m,float x,float y,float z,float scale)
        {
            Vector3 At(float h)=>new Vector3(x,y+h*scale,z);
            m.Rod(At(.36f),At(.88f),.025f,.025f,11,5);
            m.Rod(At(-.46f),At(.46f),.16f*scale,.16f*scale,11,8);
            for(int i=-2;i<2;i++){
                float Radius(int n)=>scale*(.31f-.028f*n*n);
                m.Rod(At(i*.19f),At((i+1)*.19f),Radius(i),Radius(i+1),i==-2||i==1?5:6,10);
            }
            m.Rod(At(-.06f),At(.06f),.325f*scale,.325f*scale,10,10);
            m.Rod(At(-.73f),At(-.44f),.074f*scale,.03f,6,6);
        }

        private static void Shrine(Model m)
        {
            m.Box(0,.26f,0,8.2f,.52f,5.2f,0);
            m.Box(0,.66f,0,7.8f,.28f,4.9f,1);
            m.Box(0,2.14f,.15f,6.3f,2.7f,3.7f,4);
            m.Box(0,1.05f,-.10f,7.3f,.33f,4.7f,5);
            for (int i=0;i<5;i++)
            {
                float x=(i-2)*1.52f;
                m.Box(x,2.39f,-2.05f,.24f,2.6f,.25f,5);
                m.Box(x,1.18f,-2.05f,.38f,.31f,.38f,11);
            }
            for (int side=-1;side<=1;side+=2)
            {
                Screen(m,side*1.97f,2.33f,-1.73f,1.23f,1.62f,5);
                m.Box(side*3.22f,2.4f,.05f,.14f,2.3f,.2f,5);
                m.Box(side*3.29f,2.16f,.52f,.12f,1.21f,2.16f,5);
                m.Box(side*3.38f,2.16f,.52f,.13f,.98f,1.9f,4);
                for(int i=0;i<6;i++)m.Box(side*3.47f,2.15f,-.26f+i*.31f,.12f,1.14f,.065f,5);
                m.Box(side*2.43f,1.56f,-2.38f,1.94f,.14f,.16f,6);
                for(int i=0;i<5;i++)m.Box(side*(1.62f+i*.40f),1.35f,-2.38f,.095f,.50f,.13f,5);
            }
            m.Box(0,2.03f,-1.77f,1.25f,2.06f,.17f,11);
            m.Box(0,3.22f,-2.03f,7.18f,.26f,.37f,5);
            m.Box(0,3.52f,0,7.56f,.24f,4.04f,9);
            Roof(m,0,3.62f,.06f,8.3f,5.40f,1.66f,7,8,true);
            Roof(m,0,2.88f,-2.53f,3.66f,2.17f,.87f,7,8,true);
            for(int s=-1;s<=1;s+=2){
                Chochin(m,s*2.49f,2.66f,-2.62f,1.12f);
                m.Box(s*3.58f,2.62f,-2.18f,.18f,2.39f,.19f,5);
                m.Box(s*3.58f,3.26f,-2.18f,.52f,.17f,.66f,9);
                m.Box(s*3.58f,3.07f,-2.18f,.40f,.18f,.48f,6);
            }
            for(int i=0;i<5;i++)m.Box(0,.10f+i*.091f,-3.07f+i*.125f,2.5f,.20f+i*.182f,.28f,1);
            m.Box(0,1.37f,-2.12f,.85f,.53f,.58f,3);
            for(int i=0;i<5;i++)m.Box(-.32f+i*.16f,1.65f,-2.12f,.08f,.06f,.57f,2);
        }

        private static void Torii(Model m)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*1.43f;
                m.Box(x,.19f,0,.57f,.38f,.59f,0);
                m.Rod(new Vector3(x,.29f,0),new Vector3(x*.95f,3.33f,0),.19f,.14f,6,12);
                m.Rod(new Vector3(x,.28f,0),new Vector3(x,.80f,0),.218f,.195f,11,12);
            }
            m.Box(0,2.59f,0,3.73f,.22f,.30f,5);
            m.Box(0,3.00f,0,.36f,.58f,.32f,5);
            for(int i=0;i<10;i++)
            {
                float x=(i-4.5f)*.45f;
                float y=3.31f+.14f*Mathf.Pow(x/2,4);
                m.Box(x,y,0,.46f,.28f,.44f,6);
                m.Box(x,y+.17f,0,.46f,.13f,.58f,7);
            }
            m.Box(0,2.98f,-.19f,.40f,.52f,.10f,11);
            for(int i=0;i<12;i++)
            {
                Vector3 Point(int n)=>new Vector3(-1.36f+n*2.72f/12,2.39f-.23f*Mathf.Sin(n*Mathf.PI/12),-.21f);
                m.Rod(Point(i),Point(i+1),.041f,.041f,9,6);
            }
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.43f, y=2.14f+Mathf.Abs(i-2)*.065f;
                m.Quad(new Vector3(x-.05f,y+.08f,-.26f),new Vector3(x+.067f,y+.08f,-.27f),
                       new Vector3(x+.04f,y-.28f,-.31f),new Vector3(x-.13f,y-.18f,-.26f),4,true);
            }
        }

        private static void House(Model m,float w,float d,float h,int style)
        {
            float z=-d*.5f;
            m.Box(0,.18f,0,w+.46f,.36f,d+.45f,0);
            m.Box(0,h*.50f+.29f,0,w,h,d,4);
            m.Box(0,.56f,0,w+.08f,.42f,d+.08f,3);
            m.Box(0,h+.17f,0,w+.16f,.29f,d+.16f,2);
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*w*.241f;
                m.Box(x,h*.52f,z-.055f,.15f,h,.19f,2);
                m.Box(x,h*.52f,-z+.055f,.15f,h,.19f,2);
            }
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(side*w*.503f,h*.44f,0,.12f,.13f,d,2);
                m.Box(side*w*.508f,h*.58f,d*.13f,.16f,1.22f,d*.37f,2);
                m.Box(side*w*.531f,h*.58f,d*.13f,.09f,.98f,d*.31f,4);
                for(int i=0;i<4;i++)m.Box(side*w*.55f,h*.58f,d*(i*.08f+.01f),.08f,1.13f,.059f,2);
                m.Box(side*w*.55f,h*.58f,d*.13f,.08f,.065f,d*.34f,2);
                m.Box(side*w*.54f,h*.58f-.61f,d*.13f,.25f,.12f,d*.43f,3);
                Screen(m,side*w*.321f,h*.52f+.36f,z-.15f,w*.25f,1.26f,2);
                float rearX=side*w*.25f,rearY=h*.54f+.24f;
                m.Box(rearX,rearY,-z+.07f,w*.26f,1.02f,.12f,2);
                m.Box(rearX,rearY,-z+.15f,w*.22f,.83f,.09f,4);
                for(int bar=-1;bar<=1;bar++)m.Box(rearX+bar*w*.064f,rearY,-z+.21f,.048f,.87f,.045f,2);
                m.Box(rearX,rearY-.56f,-z+.14f,w*.29f,.12f,.27f,3);
            }
            m.Box(0,1.20f,z-.10f,w*.24f,1.91f,.17f,2);
            Screen(m,0,1.30f,z-.20f,w*.18f,1.56f,3);
            m.Box(0,.15f,z-.27f,w*.53f,.30f,.54f,1);
            Roof(m,0,h+.28f,.02f,w+.66f,d+.75f,style==1?1.72f:1.54f,style==0?9:7,style==0?10:8,false);
            if(style==1)
            {
                float deck=h+1.88f;
                m.Box(0,deck,0,1.74f,.22f,1.46f,2);
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)
                    m.Box(a*.65f,deck+.61f,b*.53f,.14f,1.25f,.14f,5);
                m.Rod(new Vector3(0,deck+.35f,0),new Vector3(0,deck+.96f,0),.39f,.24f,9,12);
                m.Rod(new Vector3(0,deck+.29f,0),new Vector3(0,deck+.39f,0),.44f,.44f,10,12);
                Roof(m,0,deck+1.13f,0,2.1f,1.84f,.66f,7,8,true);
                Roof(m,0,2.15f,z-.25f,w+.50f,1.52f,.53f,7,8,false);
                m.Box(0,2.77f,z-.16f,w*.33f,.59f,.13f,2);
                m.Box(0,2.77f,z-.245f,w*.28f,.43f,.08f,4);
            }
            else
            {
                int fabric=style==0?5:12;
                m.Box(0,2.46f,z-.12f,w*.88f,.16f,.24f,2);
                for(int i=0;i<9;i++)
                {
                    float x=(i-4)*w*.085f;
                    m.Quad(new Vector3(x-w*.043f,2.44f,z),new Vector3(x+w*.043f,2.44f,z),
                           new Vector3(x+w*.043f,1.95f,z-1.05f),new Vector3(x-w*.043f,1.95f,z-1.05f),fabric,true);
                    m.Box(x,1.77f,z-1.035f,w*.080f,.38f,.06f,fabric);
                    m.Box(x,1.63f,z-1.074f,w*.078f,.052f,.03f,10);
                    if(i%2==0)m.Rod(new Vector3(x,1.82f,z-1.06f),new Vector3(x,1.82f,z-1.12f),.10f,.10f,4,8);
                }
                for(int side=-1;side<=1;side+=2){
                    m.Box(side*w*.45f,2.45f,z-.58f,.14f,.14f,1.41f,2);
                    Chochin(m,side*w*.45f,1.88f,z-1.16f,.75f);
                }
                for(int side=-1;side<=1;side+=2)m.Box(side*w*.38f,.97f,z-1,.11f,1.94f,.12f,2);
                m.Box(w*.29f,.66f,z-.62f,w*.33f,.95f,.60f,3);
                for(int i=0;i<3;i++)m.Box(w*(.18f+i*.105f),1.19f,z-.65f,.32f,.22f,.32f,i==1?9:14);
                if(style==0)MarketStall(m,-w*.4f,z-1.39f);
                else {
                    // Herb shop: two bound tubs beneath the awning, inside the posts.
                    for(int i=0;i<2;i++){
                        float x=-w*.29f+i*.72f;
                        var foot=new Vector3(x,.08f,z-.62f);
                        m.Rod(foot,foot+Vector3.up*.65f,.28f,.34f,3,8);
                        m.Rod(foot+Vector3.up*.53f,foot+Vector3.up*.60f,.35f,.35f,2,8);
                        m.Rod(foot+Vector3.up*.64f,foot+Vector3.up*.87f,.29f,.14f,i==0?9:14,8);
                    }
                }
            }
        }

        private static void MarketStall(Model m,float x,float z)
        {
            var tip=new Vector3(x,2.78f,z);
            m.Rod(new Vector3(x,0,z),tip,.06f,.04f,2,7);
            Vector3 Rim(int i,float r)=>tip+new Vector3(Mathf.Cos(i*Mathf.PI/8)*r,-.43f*r,Mathf.Sin(i*Mathf.PI/8)*r);
            for(int i=0;i<16;i++){
                var a=Rim(i,1.17f);var b=Rim(i+1,1.17f);
                m.Quad(Rim(i,.05f),Rim(i+1,.05f),b,a,i%4<2?6:4,true);
                m.Rod(a,b,.036f,.036f,5,5);
                m.Rod(tip,a,.018f,.022f,9,4);
            }
            m.Rod(tip,tip+Vector3.up*.22f,.11f,.05f,10,8);
            m.Box(x,.52f,z-.28f,1.82f,.88f,.73f,2);
            m.Box(x,1,z-.28f,1.92f,.14f,.85f,3);
            for(int i=0;i<3;i++){
                m.Box(x+(i-1)*.57f,1.14f,z-.28f,.54f,.20f,.69f,9);
                for(int j=0;j<4;j++)m.Crown(new Vector3(x+(i-1)*.57f+(j%2-.5f)*.24f,1.27f,z-.42f+(j/2)*.27f),.15f,.17f,.15f,i==0?6:i==1?16:10,j,7);
            }
        }

        private static void Screen(Model m,float x,float y,float z,float w,float h,int trim)
        {
            m.Box(x,y,z,w,h,.15f,trim);
            m.Box(x,y,z-.09f,w-.19f,h-.19f,.10f,4);
            for(int i=0;i<3;i++)m.Box(x+(i-1)*w*.24f,y,z-.152f,.066f,h-.1f,.046f,trim);
            m.Box(x,y,z-.152f,w,.065f,.046f,trim);
            m.Box(x,y-h*.5f-.055f,z-.18f,w+.15f,.11f,.32f,3);
            m.Box(x,y+h*.5f+.045f,z-.15f,w+.13f,.10f,.25f,trim);
        }

        // The eaves kick up at the corners. Separate fascia, gables, tile courses and ridge
        // keep the roof legible from both the overview and the eye-level side.
        private static void Roof(Model m,float x,float y,float z,float w,float d,float rise,int slate,int edge,bool flare)
        {
            if(slate==9){slate=120;edge=121;}
            Vector3 Point(float u,float v)
            {
                float curve=Mathf.Abs(v);
                float uplift=Mathf.Pow(Mathf.Abs(u),4)*(flare?.64f:.24f)*curve;
                return new Vector3(x+u*w*(.5f+.061f*curve),y+rise*Mathf.Pow(1-curve,1.62f)+uplift,z+v*d*.55f);
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int r=0;r<6;r++)
                {
                    float a=side*r/6f,b=side*(r+1)/6f;
                    for(int i=0;i<12;i++)
                    {
                        float l=-1+i/6f,k=l+1/6f;
                        var p=Point(l,a);var q=Point(k,a);var s=Point(k,b);var t=Point(l,b);
                        if(side==1)m.Quad(p,t,s,q,slate);else m.Quad(p,q,s,t,slate);
                        var lift=new Vector3(0,.025f,0);
                        m.Rod(p+lift,t+lift,.025f,.030f,edge,5);
                        // Quiet tile courses establish scale without a bright wire grid.
                        if(r>0)m.Rod(p+lift,q+lift,.018f,.018f,edge,4);
                        if(r==5){
                            m.Quad(t,s,s-Vector3.up*.21f,t-Vector3.up*.21f,11,true);
                            m.Rod(t,s,.07f,.07f,edge,6);
                            m.Rod(t-Vector3.up*.17f,s-Vector3.up*.17f,.033f,.033f,3,5);
                            m.Rod(t,t+Vector3.forward*side*.09f,.09f,.084f,flare?9:edge,7);
                            if(i%3==0)m.Rod(t-Vector3.up*.26f-Vector3.forward*side*.18f,t-Vector3.up*.26f+Vector3.forward*side*.12f,.046f,.038f,2,5);
                        }
                        if(i==0||i==11)
                        {
                            Vector3 pa=i==0?p:q, pb=i==0?t:s;
                            var bottomA=new Vector3(pa.x,y-.12f,pa.z);var bottomB=new Vector3(pb.x,y-.12f,pb.z);
                            m.Quad(pa,pb,bottomB,bottomA,4,true);
                            var outboard=Vector3.right*(i==0?-.05f:.05f);
                            m.Rod(bottomA+outboard,bottomB+outboard,.065f,.065f,2,5);
                            m.Rod(pa,pb,.068f,.074f,edge,8);
                            if(r==0&&side==1&&rise>.65f&&w>2.4f){
                                var ridge=pa+outboard;
                                var foot=new Vector3(ridge.x,y-.10f,z);
                                m.Rod(foot,ridge-Vector3.up*.09f,.075f,.075f,2,6);
                                for(int brace=-1;brace<=1;brace+=2)
                                    m.Rod(foot+Vector3.forward*(brace*d*.31f),Vector3.Lerp(foot,ridge,.67f),.045f,.045f,2,5);
                            }
                        }
                    }
                }
            }
            m.Rod(Point(-1.04f,0)+Vector3.up*.09f,Point(1.04f,0)+Vector3.up*.09f,.12f,.12f,slate,10);
            for(int side=-1;side<=1;side+=2){
                var end=Point(side,0);
                m.Rod(end,end+new Vector3(side*.20f,.42f,0),.19f,.065f,flare?9:edge,8);
                if(flare)m.Rod(end+Vector3.up*.26f,end+new Vector3(side*.25f,.58f,0),.105f,.018f,10,6);
            }
        }

        public static Mesh CreatePropertyEstate(int type,int level,out int[] materials)
        {
            var model=new Model();
            PropertyEstate(model,Mathf.Clamp(type,0,2),Mathf.Clamp(level,1,3));
            return model.Finish("Property estate "+type+" level "+level,out materials);
        }

        private static void PropertyEstate(Model m,int type,int level)
        {
            bool mill=type==2,shop=type==1;
            m.Box(0,.19f,0,2.46f,.38f,2.08f,0);
            m.Box(0,.42f,0,2.55f,.16f,2.15f,3);
            for(int s=-1;s<=1;s+=2){
                if(mill)for(int t=-1;t<=1;t+=2)m.Box(s*.96f,-1,t*.78f,.21f,2.2f,.21f,2);
                Chochin(m,s*.91f,1.28f,-.97f,shop?.62f:.42f);
            }
            for(int floor=0;floor<level;floor++){
                float y=.48f+floor*1.14f,w=2.06f-floor*.24f,d=1.55f-floor*.17f;
                bool top=floor==level-1;
                m.Box(0,y+.61f,0,w,1.22f,d,mill?3:4);
                m.Box(0,y+1.12f,0,w+.12f,.16f,d+.14f,shop?5:2);
                for(int side=-1;side<=1;side+=2){
                    m.Box(side*w*.48f,y+.57f,-d*.5f,.12f,1.14f,.14f,2);
                    Screen(m,side*w*.23f,y+.57f,-d*.51f,w*.40f,.89f,2);
                    m.Box(side*w*.5f,y+.58f,0,.07f,.54f,d*.68f,10);
                    for(int i=-1;i<=1;i++)m.Box(side*w*.52f,y+.58f,i*.32f,.08f,.65f,.06f,2);
                }
                if(shop&&floor==0)for(int i=-2;i<=2;i++)
                    m.Box(i*.33f,y+.91f,-1.01f,.31f,.44f,.055f,i==0?9:5);
                if(floor>0){
                    m.Box(0,y+.33f,-d*.68f,w+.12f,.085f,.12f,5);
                    for(int i=-2;i<=2;i++)m.Box(i*w*.24f,y+.2f,-d*.68f,.075f,.35f,.08f,5);
                }
                Roof(m,0,y+1.21f,0,w+.5f,d+.61f,top?.84f:.39f,
                    type==0&&level==1?9:7,type==0&&level==1?10:8,level>1||shop);
            }
            if(mill){
                var hub=new Vector3(-.57f,.98f,-1.17f);
                Vector3 Rim(int i)=>hub+.72f*new Vector3(Mathf.Cos(i*Mathf.PI/6),Mathf.Sin(i*Mathf.PI/6),0);
                for(int i=0;i<12;i++){
                    m.Rod(Rim(i),Rim(i+1),.093f,.093f,2,6);
                    m.Rod(hub,Rim(i),.045f,.05f,9,5);
                    m.Box(Rim(i).x,Rim(i).y,hub.z,.14f,.14f,.32f,3);
                }
                m.Rod(hub+Vector3.forward*.46f,hub-Vector3.forward*.23f,.16f,.12f,10,8);
            }
        }

        public static readonly Vector3 WheelHub=new Vector3(-2.83f,1.53f,.12f);
        private static void Wheel(Model m,Vector3 center)
        {
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                Vector3 Rim(float angle)=>center+new Vector3(0,Mathf.Sin(angle),Mathf.Cos(angle))*1.39f;
                for(int side=-1;side<=1;side+=2)
                {
                    var off=Vector3.right*side*.27f;
                    m.Rod(Rim(a)+off,Rim(b)+off,.095f,.095f,3,6);
                    m.Rod(center+off,Rim(a)+off,.039f,.062f,3,6);
                }
                var lip=(Rim(a)-center)*.15f;
                var half=Vector3.right*.36f;
                m.Quad(Rim(a)-half,Rim(a)+half,Rim(a)+half+lip,Rim(a)-half+lip,3,true);
                m.Rod(Rim(a)-half+lip,Rim(a)+half+lip,.044f,.044f,9,6);
            }
            m.Rod(center-Vector3.right*.42f,center+Vector3.right*.52f,.21f,.21f,9,10);
        }

        private static void Bridge(Model m)
        {
            for(int i=0;i<12;i++)m.Box((i-5.5f)*.31f,.015f,0,.30f,.18f,2.62f,i%3==1?9:3);
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*1.34f;
                for(int i=0;i<4;i++)m.Box((i-1.5f)*1.18f,.39f,z,.15f,.87f,.17f,2);
                m.Box(0,.68f,z,3.68f,.115f,.15f,3);
                m.Box(0,.37f,z,3.68f,.086f,.11f,2);
                m.Box(0,-.11f,side*1.09f,3.8f,.27f,.28f,2);
            }
        }

        private static void Lantern(Model m)
        {
            m.Box(0,.11f,0,.53f,.22f,.53f,0);
            m.Rod(Vector3.up*.2f,Vector3.up*.78f,.19f,.105f,0,8);
            m.Box(0,.86f,0,.44f,.18f,.44f,0);
            m.Box(0,1.08f,0,.33f,.34f,.33f,10);
            for(int i=0;i<4;i++)m.Box(i%2==0?-.18f:.18f,1.08f,i/2==0?-.18f:.18f,.071f,.39f,.071f,0);
            m.Rod(Vector3.up*1.27f,Vector3.up*1.50f,.38f,.06f,7,4);
            m.Box(0,1.50f,0,.12f,.15f,.12f,0);
        }

        private static void Tree(Model m,int style,bool printed=false)
        {
            if(style==3)
            {
                for(int i=0;i<5;i++)
                {
                    var p=new Vector3(Mathf.Sin(i*2.4f)*.43f,0,Mathf.Cos(i*2.4f)*.46f);
                    var end=p+new Vector3(Mathf.Sin(i)*.28f,3.3f+i*.21f,.22f);
                    m.Rod(p,end,.067f,.026f,15,6);
                    for(int j=1;j<7;j++)
                    {
                        var joint=Vector3.Lerp(p,end,j/7f);m.Rod(joint,joint+.055f*Vector3.up,.069f-j*.004f,.062f-j*.004f,14,6);
                        if(j>2)
                        {
                            var leaf=joint+new Vector3((i%2==0?1:-1)*(.42f+.06f*j),.12f,.12f);
                            m.Rod(joint,leaf,.017f,.009f,14,5);
                            m.Crown(leaf,.73f,.16f,.33f,14+(i+j)%3,i*7+j,7);
                        }
                    }
                }
                return;
            }
            var bend=new Vector3(.16f,1.08f,.06f);
            var fork=new Vector3(-.13f,2.12f,.17f);
            m.Rod(Vector3.zero,bend,.24f,.17f,2,10);
            m.Rod(bend,fork,.17f,.095f,2,10);
            for(int root=0;root<5;root++){
                float a=root*1.257f;m.Rod(new Vector3(Mathf.Cos(a)*.63f,.015f,Mathf.Sin(a)*.53f),bend*.36f,.035f,.16f,2,7);
            }
            if(printed){
                // Atlas cells depict a complete crown, not a leaf cluster. Repeating them
                // on every branch duplicated entire crowns and produced stacked cutouts.
                int cell=style==1?0:style==2?2:3;
                float width=style==2?1.48f:1.78f;
                float height=style==2?1.95f:1.65f;
                var center=new Vector3(0,style==2?2.65f:2.45f,0);
                m.Rod(bend,new Vector3(-.64f,1.93f,.06f),.10f,.035f,2,8);
                m.Rod(bend,new Vector3(.69f,1.89f,.04f),.095f,.032f,2,8);
                m.Bough(center,width,height,cell,0);
                return;
            }
            void Cluster(Vector3 center,float width,float depth,float height,int color,int seed)
            {
                // Broad overlapping paper leaves read as a crown rather than tiny shards.
                m.Crown(center,width*.90f,height*.74f,depth*.89f,color,seed,16);
                for(int layer=0;layer<2;layer++)for(int leaf=0;leaf<11;leaf++){
                    float a=leaf*2.39996f+seed*.7f;
                    float radius=Mathf.Sqrt((leaf+.5f)/11f)*(1-layer*.24f);
                    var p=center+new Vector3(Mathf.Cos(a)*width*radius,height*(layer*.40f+.16f*(1-radius)),Mathf.Sin(a)*depth*radius);
                    m.Leaf(p,.47f+.08f*Mathf.Sin(a*3),.31f+.04f*Mathf.Cos(a),a,Mathf.Sin(a+seed)*.12f,color+((leaf+layer)%5==0&&color<19?1:0));
                }
            }
            if(style==2)
            {
                for(int i=0;i<6;i++){
                    float a=i*2.4f;var tip=new Vector3(Mathf.Sin(a)*(.8f-i*.09f),1.35f+i*.4f,Mathf.Cos(a)*(.65f-i*.07f));
                    m.Rod(bend,tip,.085f,.035f,2,7);Cluster(tip,1.12f-i*.095f,.87f-i*.065f,.42f,i%3==0?14:15,17+i);
                }
                return;
            }
            int leafIndex=style==1?17:14;
            for(int i=0;i<7;i++)
            {
                float a=i*2.4f;
                var p=new Vector3(Mathf.Sin(a)*(i<4?1.04f:.59f),1.88f+i*.16f,Mathf.Cos(a)*.80f);
                m.Rod(bend,p*.78f+Vector3.up*.11f,.11f,.052f,2,8);
                m.Rod(p*.78f+Vector3.up*.11f,p,.052f,.025f,2,7);
                Cluster(p,1.0f,.89f,.56f,leafIndex+i%2,i*11+1);
            }
        }

        private static void Manor(Model m)
        {
            m.Box(0,.21f,0,9.1f,.42f,5.1f,0);
            m.Box(0,2.10f,0,6.55f,3.8f,4.35f,5);
            m.Box(0,2.10f,-2.21f,6.6f,.13f,.14f,1);
            m.Box(0,3.84f,0,6.80f,.22f,4.56f,1);
            Roof(m,0,3.94f,0,6.95f,4.75f,2.1f,7,8,false);
            for(int side=-1;side<=1;side+=2)
            {
                var tower=new Vector3(side*3.6f,0,-.58f);
                m.Rod(tower+Vector3.up*.33f,tower+Vector3.up*4.66f,1.30f,1.24f,5,8);
                m.Rod(tower+Vector3.up*4.54f,tower+Vector3.up*4.76f,1.40f,1.41f,1,8);
                m.Rod(tower+Vector3.up*4.71f,tower+Vector3.up*7.16f,1.47f,.03f,7,8);
                m.Rod(tower+Vector3.up*7.05f,tower+Vector3.up*7.43f,.06f,.025f,9,8);
                for(int j=0;j<2;j++)Screen(m,side*(1.20f+j*1.14f),2.95f,-2.23f,.69f,1.13f,1);
                for(int j=0;j<2;j++)Screen(m,side*(1.30f+j*.94f),1.24f,-2.25f,.61f,1.18f,1);
            }
            m.Box(0,1.21f,-2.24f,1.4f,1.98f,.18f,1);
            m.Box(0,1.15f,-2.36f,.99f,1.65f,.16f,12);
            Roof(m,0,2.15f,-2.46f,1.90f,1.18f,.65f,7,8,false);
            for(int j=0;j<4;j++)m.Box(0,.08f+j*.07f,-3.03f+j*.13f,1.72f,.16f+j*.14f,.24f,1);
        }

        private static void Temple(Model m)
        {
            m.Box(0,.20f,0,5.96f,.40f,3.02f,0);
            for(int s=-1;s<=1;s+=2)
            {
                m.Box(s*1.58f,1.56f,0,.32f,2.73f,2.26f,2);
                m.Box(s*2.25f,1.53f,0,1.12f,2.45f,2.08f,4);
            }
            m.Box(0,2.89f,0,5.74f,.4f,2.50f,3);
            Roof(m,0,3.10f,0,6.12f,3.56f,1.24f,7,8,true);
            m.Rod(new Vector3(0,2.27f,0),new Vector3(0,1.08f,0),.18f,.42f,9,12);
        }

        private static void DyeHouse(Model m)
        {
            House(m,4.1f,3.85f,2.42f,1);
            for(int i=0;i<2;i++)
            {
                float x=i==0?-1.7f:1.7f;
                m.Rod(new Vector3(x,0,-3),new Vector3(x,2.55f,-3),.075f,.06f,3,6);
            }
            m.Rod(new Vector3(-1.85f,2.46f,-3),new Vector3(1.85f,2.46f,-3),.07f,.07f,2,6);
            for(int i=0;i<4;i++)
            {
                float x=-1.48f+i*.77f;
                m.Quad(new Vector3(x,2.45f,-3),new Vector3(x+.66f,2.45f,-3),
                       new Vector3(x+.62f,1.22f,-3.23f),new Vector3(x,1.16f,-3.16f),i%2==0?8:13,true);
            }
            for(int i=0;i<2;i++)
            {
                var foot=new Vector3(2.5f,0,-1.1f+i*1.2f);
                m.Rod(foot,foot+Vector3.up*.83f,.43f,.52f,3,10);
                m.Rod(foot+Vector3.up*.83f,foot+Vector3.up*.85f,.45f,.45f,8,10);
            }
        }

        private static void TeaBooth(Model m)
        {
            m.Box(0,.15f,0,3.35f,.3f,2.5f,1);
            foreach(int side in new[]{-1,1})
            {
                m.Box(side*1.35f,1.35f,.86f,.17f,2.5f,.17f,2);
                m.Box(side*1.35f,1.35f,-.86f,.17f,2.5f,.17f,2);
            }
            m.Box(0,.76f,-.63f,2.95f,.85f,.58f,3);
            m.Box(0,1.24f,-.63f,3.14f,.12f,.80f,9);
            for(int i=0;i<5;i++)
            {
                float x=-1.36f+i*.56f;
                m.Box(x+.23f,2.11f,-1.01f,.50f,.68f,.09f,i%2==0?12:17);
                m.Rod(new Vector3(x+.24f,1.32f,-.72f),new Vector3(x+.24f,1.55f,-.72f),.15f,.17f,4,7);
            }
            Roof(m,0,2.56f,0,3.64f,2.72f,.76f,7,8,false);
        }

        private static void Pagoda(Model m)
        {
            m.Box(0,.23f,0,5.05f,.46f,5.05f,0);
            for(int i=0;i<3;i++)
            {
                float width=4.35f-i*.78f,y=.46f+i*2.25f;
                m.Box(0,y+.92f,0,width,1.84f,width,4);
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)
                    m.Box(a*width*.49f,y+.89f,b*width*.49f,.25f,1.78f,.25f,5);
                Screen(m,0,y+.94f,-width*.51f,width*.39f,1.21f,2);
                m.Box(0,y+1.7f,0,width+.24f,.22f,width+.24f,5);
                Roof(m,0,y+1.85f,0,width+1.55f,width+1.55f,1.07f,7,8,true);
            }
            m.Rod(new Vector3(0,7.54f,0),new Vector3(0,9.38f,0),.14f,.036f,9,8);
            for(int i=0;i<4;i++)m.Rod(new Vector3(0,7.9f+i*.22f,0),new Vector3(0,8.02f+i*.22f,0),.32f-i*.043f,.21f-i*.035f,9,10);
        }

        private static void SummitSanctuary(Model m)
        {
            Shrine(m);
            for(int side=-1;side<=1;side+=2)
            {
                m.Rod(new Vector3(side*4.1f,0,1.6f),new Vector3(side*4.1f,6.1f,1.6f),.39f,.26f,2,10);
                m.Rod(new Vector3(side*4.1f,4.8f,1.6f),new Vector3(side*4.1f,5.21f,1.6f),.35f,.35f,9,10);
            }
            for(int i=0;i<12;i++)
            {
                Vector3 P(int j)=>new Vector3(-3.3f+j*.55f,3.8f-.76f*Mathf.Sin(j*Mathf.PI/12),-2.41f);
                m.Rod(P(i),P(i+1),.14f,.14f,i%2==0?9:10,7);
                if(i%3==1)m.Box(P(i).x,P(i).y-.32f,-2.44f,.19f,.57f,.10f,4);
            }
        }

        private static void ClockPavilion(Model m)
        {
            m.Box(0,.22f,0,4.9f,.44f,3.7f,0);
            m.Box(0,2.1f,0,4.54f,3.48f,3.35f,12);
            for(int i=-1;i<=1;i++) Screen(m,i*1.38f,2.04f,-1.74f,.76f,1.82f,1);
            m.Box(0,3.77f,0,4.86f,.28f,3.66f,4);
            Roof(m,0,3.95f,0,5.05f,3.92f,1.45f,7,8,false);
            m.Box(0,5.71f,0,2.01f,2.8f,1.94f,12);
            m.Box(0,6.11f,-1.01f,1.44f,1.42f,.14f,9);
            m.Rod(new Vector3(0,6.11f,-1.07f),new Vector3(0,6.11f,-1.16f),.59f,.59f,4,12);
            m.Rod(new Vector3(0,6.11f,-1.20f),new Vector3(-.24f,6.36f,-1.20f),.041f,.041f,11,5);
            m.Rod(new Vector3(0,6.11f,-1.20f),new Vector3(.31f,6.25f,-1.20f),.039f,.039f,11,5);
            m.Rod(new Vector3(0,7.08f,0),new Vector3(0,9.5f,0),1.68f,.05f,7,8);
            m.Rod(new Vector3(0,9.46f,0),new Vector3(0,10.16f,0),.09f,.018f,9,8);
        }

        private static void BasaltPortal(Model m)
        {
            m.Box(0,.20f,0,6.8f,.4f,2.58f,0);
            for(int i=0;i<9;i++)
            {
                float a=i*Mathf.PI/8;
                var foot=new Vector3(2.42f*Mathf.Cos(a),.9f+2.63f*Mathf.Sin(a),0);
                m.Rod(foot,foot+new Vector3(.12f*Mathf.Cos(a),1.28f,.15f),.85f,.72f,i%3==0?12:7,6);
            }
            m.Box(0,1.68f,.53f,3.63f,2.92f,.33f,11);
            m.Box(0,2.09f,.28f,1.16f,2.11f,.13f,12);
            for(int i=-1;i<=1;i+=2)
            {
                m.Rod(new Vector3(i*2.46f,0,-1.05f),new Vector3(i*2.46f,.81f,-1.05f),.50f,.34f,0,7);
                m.Rod(new Vector3(i*2.46f,.8f,-1.05f),new Vector3(i*2.46f,1.49f,-1.05f),.34f,.02f,6,6);
            }
        }

        private static void PrayerRack(Model m)
        {
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(side*1.48f,.14f,0,.46f,.28f,.48f,0);
                m.Box(side*1.48f,1.42f,0,.23f,2.68f,.21f,5);
            }
            Roof(m,0,2.76f,0,3.72f,1.42f,.60f,7,8,true);
            for(int row=0;row<2;row++)
            {
                float y=2.20f-row*.69f;
                m.Box(0,y,0,3.17f,.10f,.13f,2);
                for(int j=0;j<6;j++)
                {
                    float x=-1.23f+j*.48f;
                    m.Rod(new Vector3(x,y,-.09f),new Vector3(x+.03f,y-.21f,-.13f),.019f,.017f,5,5);
                    m.Box(x+.03f,y-.38f,-.12f,.37f,.31f,.06f,j%3==0?10:9);
                    m.Box(x+.01f,y-.35f,-.159f,.11f,.10f,.02f,j%2==0?5:2);
                }
            }
        }

        private static void Granary(Model m)
        {
            // White plaster kura with a tiled fire door, gable crest and loading hoist.
            m.Box(0,.36f,0,4.96f,.72f,4.04f,0);
            m.Box(0,2.13f,0,4.58f,2.98f,3.7f,4);
            for(int i=0;i<5;i++)
            {
                float x=-1.80f+i*.90f;
                m.Box(x,.99f,-1.86f,.84f,.54f,.10f,7);
                m.Box(x,1.49f,-1.86f,.84f,.39f,.10f,8);
            }
            m.Box(-.50f,1.78f,-1.95f,1.57f,2.16f,.21f,2);
            m.Box(-.50f,1.83f,-2.085f,1.24f,1.84f,.12f,3);
            for(int j=0;j<3;j++)m.Box(-.50f,1.13f+.64f*j,-2.17f,1.27f,.11f,.08f,11);
            Roof(m,0,3.61f,.02f,5.35f,4.48f,1.64f,7,8,false);
            m.Box(.98f,2.83f,-1.91f,.83f,.61f,.14f,11);
            for(int j=0;j<3;j++)m.Box(.69f+j*.29f,2.83f,-2.0f,.08f,.68f,.09f,4);
            m.Box(-.50f,2.98f,-2.44f,.15f,.19f,1.55f,2);
            m.Rod(new Vector3(-.50f,2.90f,-3.02f),new Vector3(-.50f,1.27f,-3.02f),.028f,.028f,9,6);
            for(int j=0;j<4;j++)
            {
                float x=.42f+j%2*.68f,z=-2.44f-j/2*.65f;
                m.Rod(new Vector3(x,.29f,z),new Vector3(x+.51f,.29f,z),.29f,.29f,9,8);
                m.Rod(new Vector3(x+.21f,.29f,z),new Vector3(x+.26f,.29f,z),.30f,.30f,2,8);
            }
        }

        private static void Conservatory(Model m)
        {
            // Ribbed lancet glass bays terminate at an octagonal orangery lantern.
            m.Box(0,.30f,0,6.6f,.60f,3.88f,0);
            m.Box(0,.78f,0,6.42f,.43f,3.65f,12);
            m.Box(0,1.97f,0,6.30f,2.00f,3.45f,13);
            foreach(int side in new[]{-1,1})
            {
                for(int j=0;j<7;j++)
                {
                    float x=-3+j;
                    m.Box(x,2.02f,side*1.76f,.12f,2.17f,.13f,4);
                    if(j<6)
                    {
                        m.Rod(new Vector3(x,2.19f,side*1.81f),new Vector3(x+.5f,2.85f,side*1.82f),.045f,.045f,4,6);
                        m.Rod(new Vector3(x+.5f,2.85f,side*1.82f),new Vector3(x+1,2.19f,side*1.81f),.045f,.045f,4,6);
                    }
                }
                m.Box(0,1.44f,side*1.79f,6.49f,.10f,.12f,1);
                m.Box(0,3.01f,side*1.78f,6.54f,.17f,.16f,4);
                for(int j=0;j<7;j++)
                {
                    float x=-3.1f+j*1.035f;
                    m.Rod(new Vector3(x,3.04f,side*1.78f),new Vector3(x,4.09f,0),.07f,.07f,4,6);
                }
                m.Quad(new Vector3(-3.19f,3.01f,side*1.72f),new Vector3(3.19f,3.01f,side*1.72f),
                       new Vector3(3.19f,4.04f,0),new Vector3(-3.19f,4.04f,0),13,true);
            }
            m.Rod(new Vector3(0,3.76f,0),new Vector3(0,4.71f,0),1.00f,.83f,4,8);
            m.Rod(new Vector3(0,4.66f,0),new Vector3(0,5.86f,0),1.08f,.10f,7,8);
            m.Rod(new Vector3(0,5.79f,0),new Vector3(0,6.23f,0),.09f,.015f,9,8);
        }

        private static void Atelier(Model m)
        {
            // Crooked blue observatory, brass astrolabe and a chimney with a bent cap.
            House(m,4.8f,3.6f,2.70f,2);
            m.Rod(new Vector3(1.32f,.22f,.39f),new Vector3(1.32f,4.63f,.39f),1.15f,1.01f,3,8);
            m.Rod(new Vector3(1.32f,4.02f,.39f),new Vector3(1.32f,4.74f,.39f),1.04f,1.04f,13,8);
            m.Rod(new Vector3(1.32f,4.72f,.39f),new Vector3(.96f,6.52f,.47f),1.70f,.42f,7,9);
            m.Rod(new Vector3(.96f,6.52f,.47f),new Vector3(.28f,7.39f,.57f),.43f,.025f,8,9);
            m.Rod(new Vector3(-1.78f,3.32f,.70f),new Vector3(-1.78f,5.24f,.70f),.33f,.29f,12,7);
            m.Rod(new Vector3(-1.78f,5.12f,.70f),new Vector3(-2.24f,5.58f,.70f),.31f,.32f,12,7);
            var center=new Vector3(-1.44f,1.66f,-3.02f);
            m.Rod(center-Vector3.up*1.60f,center,.27f,.12f,9,7);
            for(int k=0;k<16;k++)
            {
                Vector3 P(int j)=>center+new Vector3(Mathf.Cos(j*Mathf.PI/8)*.74f,Mathf.Sin(j*Mathf.PI/8)*.75f,Mathf.Cos(j*Mathf.PI/8)*.26f);
                m.Rod(P(k),P(k+1),.055f,.055f,9,5);
            }
            m.Rod(center-new Vector3(.48f,.59f,.04f),center+new Vector3(.60f,.74f,.06f),.10f,.15f,8,7);
        }

        private static void Apothecary(Model m)
        {
            // A long engawa fronts the apothecary; the gable has a cut-out lunar crest.
            m.Box(0,.22f,0,7.7f,.44f,4.2f,0);
            m.Box(0,1.62f,.25f,7.28f,2.36f,2.65f,4);
            m.Box(0,.58f,-1.65f,7.68f,.26f,1.02f,3);
            for(int i=0;i<6;i++)
            {
                float x=-3.22f+i*1.29f;
                Screen(m,x,1.71f,-1.12f,.98f,1.69f,2);
                m.Box(x,.57f,-1.70f,.93f,.06f,.92f,9);
                if(i%2==0)m.Box(x,1.53f,-1.98f,.13f,2.22f,.13f,2);
            }
            Roof(m,0,2.88f,0,8.22f,4.66f,1.80f,7,8,true);
            m.Box(-3.01f,2.05f,-2.07f,1.15f,1.08f,.16f,12);
            var c=new Vector3(-2.94f,2.06f,-2.18f);
            for(int i=0;i<11;i++)
            {
                Vector3 Moon(int k)=>c+new Vector3(Mathf.Cos((k*22+64)*Mathf.Deg2Rad),Mathf.Sin((k*22+64)*Mathf.Deg2Rad),0)*.38f;
                m.Rod(Moon(i),Moon(i+1),.042f+.044f*Mathf.Sin(i*Mathf.PI/11),.042f+.044f*Mathf.Sin((i+1)*Mathf.PI/11),10,6);
            }
            for(int j=0;j<3;j++)
            {
                var jar=new Vector3(2.1f+j*.46f,.73f,-1.87f);
                m.Rod(jar,jar+Vector3.up*.36f,.15f,.20f,13,8);
                m.Rod(jar+Vector3.up*.36f,jar+Vector3.up*.50f,.20f,.11f,4,8);
            }
        }

        private static void BoardBridge(Model m)
        {
            // One continuous bearing deck seals the board-road cut at both stone abutments.
            m.Box(0,-.10f,0,3.92f,.18f,2.67f,2);
            for(int k=0;k<13;k++)
                m.Box((k-6)*.30f,.029f,0,.303f,.153f,2.68f,k%4==0?9:3);
            foreach(int side in new[]{-1,1})
            {
                float z=side*1.36f;
                for(int k=0;k<=4;k++)
                {
                    float x=-1.83f+k*.915f;
                    m.Box(x,.42f,z,.15f,1.05f,.15f,5);
                    m.Box(x,.98f,z,.19f,.12f,.19f,11);
                    if(k<4)m.Rod(new Vector3(x,.73f,z),new Vector3(x+.915f,.73f,z),.062f,.062f,5,6);
                }
                m.Box(0,.35f,z,3.77f,.13f,.12f,5);
                for(int end=-1;end<=1;end+=2)
                    m.Box(end*1.82f,-.46f,side*1.10f,.35f,.94f,.39f,0);
            }
        }

        private static void GardenBell(Model m)
        {
            m.Box(0,.20f,0,3.73f,.40f,3.10f,1);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                m.Box(x*1.39f,1.78f,z*1.09f,.30f,2.88f,.30f,2);
            Roof(m,0,3.32f,0,4.08f,3.45f,1.07f,7,8,true);
            m.Rod(Vector3.up*2.64f,Vector3.up*3.39f,.06f,.06f,11,6);
            m.Rod(Vector3.up*1.33f,Vector3.up*2.58f,.67f,.36f,20,12);
            m.Rod(Vector3.up*1.26f,Vector3.up*1.42f,.76f,.70f,13,12);
            m.Rod(new Vector3(-1.36f,1.58f,-.42f),new Vector3(.14f,1.58f,-.42f),.12f,.12f,3,8);
        }

        private sealed class Model
        {
            private readonly List<Vector3> vertices=new List<Vector3>();
            private readonly List<Vector2> uv=new List<Vector2>();
            private readonly Dictionary<int,List<int>> indices=new Dictionary<int,List<int>>();

            private void Face(int color,params Vector3[] points)
            {
                if(!indices.TryGetValue(color,out var faces))indices[color]=faces=new List<int>();
                int start=vertices.Count;
                vertices.AddRange(points);
                foreach(var p in points)uv.Add(new Vector2(p.x+p.z,p.y+p.z*.6f));
                for(int i=1;i<points.Length-1;i++)faces.AddRange(new[]{start,start+i,start+i+1});
            }

            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color,bool twoSided=false)
            {
                Face(color,a,b,c,d);
                if(twoSided)Face(color,d,c,b,a);
            }

            public void Box(float x,float y,float z,float w,float h,float d,int color)
            {
                var p=new Vector3(x-w/2,y-h/2,z-d/2);
                var ex=Vector3.right*w;
                var ey=Vector3.up*h;
                var ez=Vector3.forward*d;
                Quad(p,p+ey,p+ex+ey,p+ex,color);
                Quad(p+ez,p+ez+ex,p+ez+ex+ey,p+ez+ey,color);
                Quad(p,p+ez,p+ez+ey,p+ey,color);
                Quad(p+ex,p+ex+ey,p+ex+ey+ez,p+ex+ez,color);
                Quad(p+ey,p+ey+ez,p+ey+ez+ex,p+ey+ex,color);
                Quad(p,p+ex,p+ex+ez,p+ez,color);
            }

            public void Rod(Vector3 a,Vector3 b,float ra,float rb,int color,int sides)
            {
                var axis=(b-a).normalized;
                var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
                var v=Vector3.Cross(axis,u);
                Vector3 Dir(int i)=>u*Mathf.Cos(i*2*Mathf.PI/sides)+v*Mathf.Sin(i*2*Mathf.PI/sides);
                for(int i=0;i<sides;i++)
                {
                    var p=Dir(i);var q=Dir(i+1);
                    Quad(a+p*ra,a+q*ra,b+q*rb,b+p*rb,color);
                    Face(color,b,b+p*rb,b+q*rb);
                    Face(color,a,a+q*ra,a+p*ra);
                }
            }

            public void PigmentCrown(Vector3 center,Vector3 radii,int color,int seed)
            {
                const int sides=12,rings=6;
                int start=vertices.Count;
                for(int row=0;row<=rings;row++)for(int side=0;side<sides;side++){
                    float latitude=-Mathf.PI*.5f+row*Mathf.PI/rings;
                    float angle=side*Mathf.PI*2/sides;
                    float scallop=1+.14f*Mathf.Sin(angle*3+seed*.91f)+.075f*Mathf.Cos(angle*5+row*.8f+seed);
                    float r=Mathf.Cos(latitude)*scallop;
                    vertices.Add(center+new Vector3(Mathf.Cos(angle)*r*radii.x,Mathf.Sin(latitude)*radii.y,Mathf.Sin(angle)*r*radii.z));
                    uv.Add(new Vector2(side/(float)sides,row/(float)rings));
                }
                if(!indices.TryGetValue(color,out var faces))indices[color]=faces=new List<int>();
                for(int row=0;row<rings;row++)for(int side=0;side<sides;side++){
                    int a=start+row*sides+side,b=start+row*sides+(side+1)%sides,c=a+sides,d=b+sides;
                    if(row>0)faces.AddRange(new[]{a,c,b});
                    if(row<rings-1)faces.AddRange(new[]{b,c,d});
                }
            }

            public void CrownLeaves(Vector3 center,Vector3 radii,int color,int seed,int count)
            {
                for(int i=0;i<count;i++){
                    float angle=i*2.39996f+seed;
                    float y=-.48f+1.40f*((i*.618034f)%1);
                    float r=Mathf.Sqrt(1-y*y);
                    var normal=new Vector3(Mathf.Cos(angle)*r,y,Mathf.Sin(angle)*r);
                    float latitude=Mathf.Asin(y),row=(latitude+Mathf.PI*.5f)*6/Mathf.PI;
                    float scallop=1+.14f*Mathf.Sin(angle*3+seed*.91f)+.075f*Mathf.Cos(angle*5+row*.8f+seed);
                    var p=center+Vector3.Scale(new Vector3(normal.x*scallop,normal.y,normal.z*scallop),radii)*1.015f;
                    var u=Vector3.Cross(normal,Vector3.up).normalized;
                    var v=Vector3.Cross(u,normal).normalized;
                    float width=.075f+.025f*Mathf.Sin(i*3.1f),length=.14f+.035f*Mathf.Cos(i*2.7f);
                    Face(color,p-u*width,p+v*length,p+u*width,p-v*length*.7f);
                    Face(color,p-v*length*.7f,p+u*width,p+v*length,p-u*width);
                }
            }

            public void EdgeSprays(Vector3 center,Vector3 radii,int color,int seed,int count,bool blossom)
            {
                for(int i=0;i<count;i++){
                    float a=i*2.39996f+seed*.91f;
                    float h=.07f+.30f*Mathf.Sin(i*1.7f+seed);
                    var outward=new Vector3(Mathf.Cos(a),h,Mathf.Sin(a)).normalized;
                    var p=center+Vector3.Scale(outward,radii)*(.85f+.055f*Mathf.Sin(i*2.3f));
                    var tangent=Vector3.Cross(outward,Vector3.up).normalized;
                    var end=p+outward*(.12f+.035f*(i%3));
                    if(blossom){
                        var u=tangent*.115f;var v=Vector3.Cross(tangent,outward).normalized*.115f;
                        for(int petal=0;petal<5;petal++){
                            float angle=petal*1.256637f;
                            var axis=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                            var cross=(-u*Mathf.Sin(angle)+v*Mathf.Cos(angle))*.43f;
                            var middle=end+outward*.035f+axis*.58f;
                            Face(color,end,middle-cross,end+axis,middle+cross);
                            Face(color,end,middle+cross,end+axis,middle-cross);
                        }
                    }else{
                        for(int leaf=0;leaf<5;leaf++){
                            float side=leaf%2==0?1:-1;
                            var root=Vector3.Lerp(p,end,.16f+leaf*.16f);
                            var tip=root+(outward*.60f+tangent*side*.80f)*(.16f+.035f*(leaf%3));
                            var middle=Vector3.Lerp(root,tip,.56f)+Vector3.up*.035f;
                            var cross=Vector3.Cross((tip-root).normalized,outward).normalized*.047f;
                            Face(color,root,middle-cross,tip,middle+Vector3.up*.018f);
                            Face(color,root,middle+Vector3.up*.018f,tip,middle+cross);
                            Face(color,root,middle+cross,tip,middle+Vector3.up*.018f);
                            Face(color,root,middle+Vector3.up*.018f,tip,middle-cross);
                        }
                    }
                }
            }

            public void Bough(Vector3 p,float w,float h,int cell,int seed)
            {
                var tilt=Quaternion.Euler(32,0,Mathf.Sin(seed)*9);
                var x=tilt*Vector3.right*w;
                var y=tilt*Vector3.up*h;
                Face(CanopySlot,p-x-y,p-x+y,p+x+y,p+x-y);
                float u=cell%2*.5f,v=(1-cell/2)*.5f;
                int i=uv.Count-4;
                uv[i]=new Vector2(u+.004f,v+.006f);uv[i+1]=new Vector2(u+.004f,v+.496f);
                uv[i+2]=new Vector2(u+.496f,v+.496f);uv[i+3]=new Vector2(u+.496f,v+.006f);
            }

            public void Crown(Vector3 p,float width,float height,float depth,int color,int seed,int sides)
            {
                Vector3 Edge(int i,float scale,float y)
                {
                    float angle=i*2*Mathf.PI/sides;
                    float scallop=1+.13f*Mathf.Cos(i*2.24f+seed);
                    return p+new Vector3(Mathf.Cos(angle)*width*scallop*scale,y,Mathf.Sin(angle)*depth*scallop*scale);
                }
                for(int i=0;i<sides;i++)
                {
                    var a=Edge(i,1,0);var b=Edge(i+1,1,0);
                    var c=Edge(i,.49f,height*.80f);var d=Edge(i+1,.49f,height*.80f);
                    Quad(a,c,d,b,color);
                    Face(color,c,p+Vector3.up*height,d);
                    Face(color,b,p-Vector3.up*height*.38f,a);
                }
            }

            public void Leaf(Vector3 p,float width,float depth,float angle,float curl,int color)
            {
                Vector3 Point(float x,float z,float y)=>p+new Vector3(Mathf.Cos(angle)*x-Mathf.Sin(angle)*z,y,Mathf.Sin(angle)*x+Mathf.Cos(angle)*z);
                var center=Point(0,0,.08f);
                var ring=new[]{Point(-width,0,curl),Point(-width*.54f,depth,.015f),Point(width*.44f,depth,.02f),Point(width,0,-curl*.2f),Point(width*.54f,-depth,-.02f),Point(-width*.44f,-depth,.01f)};
                for(int i=0;i<6;i++){int j=(i+1)%6;Face(color,center,ring[j],ring[i]);Face(color,center,ring[i],ring[j]);}
            }

            public Mesh Finish(string name,out int[] materials)
            {
                var mesh=new Mesh{name=name};
                if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                materials=indices.Keys.OrderBy(key=>key).ToArray();
                mesh.subMeshCount=materials.Length;
                for(int i=0;i<materials.Length;i++)mesh.SetTriangles(indices[materials[i]],i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
