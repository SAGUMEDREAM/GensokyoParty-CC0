// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using GP.Session;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GP.Play01
{
    /// <summary>Visuals are driven by ordered anchors and state from the active ruleset.</summary>
    public sealed partial class QuickWorld : MonoBehaviour
    {
        private bool tour;
        private QuickNode[] MapNodes => tour ? GrandTourBoard.Nodes : QuickBoard.Nodes;
        private Play01Art art;
        private Vector3[] nodes;
        private int[] branches, exits;
        private Camera cam;
        private Light sun;
        private readonly Dictionary<string,Material> materials = new Dictionary<string,Material>();
        private readonly Dictionary<string,(Mesh mesh,Material[] mats)> models = new Dictionary<string,(Mesh,Material[])>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<TextMeshPro> signs = new List<TextMeshPro>();
        private readonly List<Renderer> scenery=new List<Renderer>();
        private readonly List<(Renderer house,Renderer wheel)> mills=new List<(Renderer,Renderer)>();
        private readonly Vector3[] stageSightTargets=new Vector3[64];
        private readonly Ray[] stageSightRays=new Ray[64];
        private readonly float[] stageSightDepth=new float[64];
        private readonly Dictionary<Mesh,(Vector3[] points,int[] triangles)> sightMeshes=new Dictionary<Mesh,(Vector3[],int[])>();
        private readonly int[] stageAhead=new int[6];
        private int stageOpponent=-1;
        private void UpdateSightline()
        {
            if(stageBoard&&!manual){
                int count=0;
                for(int i=0;i<4;i++)if(actors[i].enabled){
                    stageSightTargets[count++]=actors[i].bounds.center;
                }
                if(!overview){
                    foreach(int node in stageAhead)stageSightTargets[count++]=nodes[node]+Vector3.up*.65f;
                    foreach(int node in routeEnds)if(node>=0)stageSightTargets[count++]=nodes[node]+Vector3.up*.65f;
                }
                foreach(var estate in estates.Values){
                    if(!estate.root||!estate.root.gameObject.activeSelf)continue;
                    var renderer=estate.model.GetComponent<Renderer>();if(!renderer)continue;
                    var bounds=renderer.bounds;
                    stageSightTargets[count++]=bounds.center+Vector3.up*(bounds.extents.y*.68f);
                }
                int rays=0;
                for(int i=0;i<count;i++){
                    var pixel=cam.WorldToScreenPoint(stageSightTargets[i]);
                    if(!cam.pixelRect.Contains(pixel))continue;
                    var sight=cam.ScreenPointToRay(pixel);stageSightRays[rays]=sight;
                    stageSightDepth[rays++]=Vector3.Dot(stageSightTargets[i]-sight.origin,cam.transform.forward);
                }
                foreach(var renderer in scenery){
                    bool visible=true;var bounds=renderer.bounds;bounds.Expand(.7f);
                    for(int i=0;i<rays;i++){
                        if(bounds.IntersectRay(stageSightRays[i],out float entry)&&entry<stageSightDepth[i]-.35f&&SceneryOccludes(renderer,stageSightRays[i],stageSightDepth[i]-.35f)){visible=false;break;}
                    }
                    renderer.enabled=visible;
                }
                return;
            }
            Vector3 toward=cam.transform.forward;
            Vector3 subject=foot[active]+Vector3.up*1.7f;
            var ray=new Ray(subject-toward*37,toward);
            foreach(var renderer in scenery)
            {
                var bounds=renderer.bounds;
                bounds.Expand(.7f);
                renderer.enabled=overview||manual||!bounds.IntersectRay(ray,out float entry)||entry>=36.5f;
            }
        }
        private bool SceneryOccludes(Renderer renderer,Ray ray,float limit)
        {
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            if(!sightMeshes.TryGetValue(mesh,out var geometry)){
                geometry=(mesh.vertices,mesh.triangles);sightMeshes.Add(mesh,geometry);
            }
            var matrix=renderer.transform.worldToLocalMatrix;
            var origin=matrix.MultiplyPoint3x4(ray.origin);var direction=matrix.MultiplyVector(ray.direction);
            for(int i=0;i<geometry.triangles.Length;i+=3){
                var a=geometry.points[geometry.triangles[i]];
                var edge1=geometry.points[geometry.triangles[i+1]]-a;var edge2=geometry.points[geometry.triangles[i+2]]-a;
                var cross=Vector3.Cross(direction,edge2);float determinant=Vector3.Dot(edge1,cross);
                if(Mathf.Abs(determinant)<.000001f)continue;
                var delta=origin-a;float u=Vector3.Dot(delta,cross)/determinant;
                if(u<0||u>1)continue;
                var q=Vector3.Cross(delta,edge1);float v=Vector3.Dot(direction,q)/determinant;
                if(v<0||u+v>1)continue;
                float distance=Vector3.Dot(edge2,q)/determinant;
                if(distance>0&&distance<limit)return true;
            }
            return false;
        }
        private readonly List<Bounds> plots = new List<Bounds>();
        private Transform[] flags;
        private bool stageBoard;
        private bool stageOwnershipFlags;
        private int[] flagOwners;
        private float[] flagOpenStarted;
        private sealed class BoardBadge
        {
            public Transform root; public TextMeshPro caption; public Renderer accent; public Transform[] ranks;
            public Vector2 size; public LineRenderer tether;
        }
        private BoardBadge[] shopBadges;
        private BoardBadge[] regionBadges;
        private readonly List<Rect> markBounds=new List<Rect>(72);
        private readonly float[] landing=new float[4];
        private readonly BoardBadge[] seatBadges = new BoardBadge[4];
        private readonly Vector3[] seatBadgeAnchors = new Vector3[4];
        private LineRenderer activeRing;
        private Renderer[] shortcutCaps;
        private Transform[] shortcutBars;
        private Transform crimson;
        private readonly SpriteRenderer[] actors = new SpriteRenderer[4];
        private readonly Transform[] shadows = new Transform[4];
        private readonly Queue<Vector3>[] path = {new Queue<Vector3>(),new Queue<Vector3>(),new Queue<Vector3>(),new Queue<Vector3>()};
        private readonly Vector3[] foot = new Vector3[4], origin = new Vector3[4];
        private readonly float[] progress = new float[4];
        private readonly int[] destinations = {-1,-1,-1,-1};
        private int active;
        private bool overview = true, manual, decision;
        private Vector3 aim;
        public bool Fast;
        public bool PortraitPresentation,ReducedMotion;
        public void PanPortrait(Vector2 delta,float zoom)
        {
            manual=true;aim-=(cam.transform.right*delta.x+Vector3.Cross(cam.transform.right,Vector3.up)*delta.y*1.6f)*cam.orthographicSize*2/Mathf.Max(1,cam.pixelHeight);
            cam.orthographicSize=Mathf.Clamp(cam.orthographicSize+zoom,7,55);
        }
        public bool IsMoving => path.Any(p=>p.Count!=0);
        public Camera ViewCamera => cam;
        public bool ControlsOnRight {get;set;}
        public int CoveredSeats(Rect pixels)
        {
            int score=0;
            for(int i=0;i<actors.Length;i++){
                if(!actors[i].enabled)continue;
                var b=actors[i].bounds;
                var center=cam.WorldToScreenPoint(b.center);
                float width=Mathf.Max(b.size.x,b.size.z)/MarkPixel+12,height=b.size.y/MarkPixel+12;
                if(pixels.Overlaps(new Rect(center.x-width*.5f,center.y-height*.5f,width,height+36)))score+=i==active?5:1;
            }
            return score;
        }
        private static readonly string[] Seat = {"B23648","377DAD","459075","76559E"};
        private static Color Tint(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        private Material Ink(string hex)
        {
            if(materials.TryGetValue(hex,out var m)) return m;
            m = new Material(Resources.Load<Shader>("Paper11/StorySurface")){name="Paper "+hex,color=Tint(hex),enableInstancing=true};
            m.SetFloat("_TextureStrength",0);
            materials.Add(hex,m);return m;
        }
        private Material DistrictPaint(string model,int slot)
        {
            if(slot==120||slot==121||slot==8){
                string key="Roof finish "+slot;
                if(!materials.TryGetValue(key,out var roof)){
                    roof=new Material(Resources.Load<Shader>("Paper11/StorySurface")){name=key,enableInstancing=true};
                    roof.SetColor("_BaseColor",Tint(slot==120?"B7A077":slot==121?"C3AE85":"4B6071"));
                    roof.SetTexture("_BaseMap",Resources.Load<Texture2D>("Paper11/StoryRoof"));
                    roof.SetFloat("_TextureStrength",0);roof.SetFloat("_ContactShade",.35f);roof.SetFloat("_InkMute",1);
                    if(slot==8)roof.SetFloat("_RegionTint",1);
                    materials.Add(key,roof);
                }
                return roof;
            }
            if(slot>=110&&slot<=115){
                string key="Grove pigment "+slot;
                if(!materials.TryGetValue(key,out var leaf)){
                    leaf=new Material(Resources.Load<Shader>("Paper11/GrovePigment")){name=key,enableInstancing=true};
                    string[] colors={"75915B","809A62","E9A9B4","F2C4C8","547D64","608A70"};
                    leaf.SetColor("_BaseColor",Tint(colors[slot-110]));
                    leaf.SetTexture("_LeafWash",Resources.Load<Texture2D>("Paper11/GroveLeaves"));
                    leaf.SetFloat("_RegionTint",slot==110||slot==111?.88f:slot==114||slot==115?.22f:0);
                    leaf.SetTextureScale("_BaseMap",Vector2.one*(slot==112||slot==113?.74f:slot==114||slot==115?1.08f:.60f));
                    materials.Add(key,leaf);
                }
                return leaf;
            }
            if(slot==PaperCraftModels.CanopySlot){
                if(!materials.TryGetValue("Canopies",out var crown)){
                    crown=new Material(Resources.Load<Shader>("Paper11/Woodcut")){name="Canopies",mainTexture=Resources.Load<Texture2D>("Paper11/Canopies")};
                    materials.Add("Canopies",crown);
                }
                return crown;
            }
            string finish=model=="Basalt Portal"&&(slot==7||slot==12)?"StoryStone":slot==7?"StoryRoof":slot==2?"StoryTimberFrame":slot==3?"StoryTimber":slot==0?"CutStone":
                model=="Scarlet Manor"&&(slot==5||slot==12)?"StoryBrick":null;
            if(finish==null)return Ink(ColorUtility.ToHtmlStringRGB(PaperCraftModels.Palette[slot]));
            if(materials.TryGetValue(finish,out var mat))return mat;
            mat=new Material(Resources.Load<Shader>("Paper11/"+(finish=="CutStone"?"CutStone":"StorySurface"))){name=finish,enableInstancing=true};
            bool timber=finish=="StoryTimber"||finish=="StoryTimberFrame";
            mat.SetColor("_BaseColor",Tint(finish=="StoryRoof"?"3D5264":finish=="StoryTimberFrame"?"514338":finish=="StoryTimber"?"916B49":finish=="StoryStone"||finish=="CutStone"?"9C9D8D":"B86D63"));
            mat.SetFloat("_TextureStrength",finish=="StoryRoof"?0:finish=="StoryTimberFrame"?.35f:finish=="StoryTimber"?.60f:finish=="StoryBrick"?.85f:.55f);
            if(finish=="StoryRoof"){mat.SetFloat("_RegionTint",1);mat.SetFloat("_InkMute",1);mat.SetFloat("_ContactShade",.35f);}
            mat.SetTexture("_BaseMap",Resources.Load<Texture2D>("Paper11/"+(timber?"StoryTimber":finish)));
            // Larger painted strokes remain legible from the stage gameplay camera.
            float repeats=finish=="CutStone"?1:finish=="StoryRoof"?.20f:timber?.18f:finish=="StoryStone"?.24f:.30f;
            mat.SetTextureScale("_BaseMap",Vector2.one*repeats);
            materials.Add(finish,mat);
            return mat;
        }
        private Material Painted(string shader)
        {
            if(materials.TryGetValue(shader,out var m))return m;
            m=new Material(Resources.Load<Shader>("Paper11/"+shader)); materials.Add(shader,m);return m;
        }
        private GameObject Root(string label){var go=new GameObject(label);go.transform.SetParent(transform,false);return go;}
        private GameObject Solid(string label, PrimitiveType kind, Vector3 p, Vector3 s, string color, float yaw=0)
        {
            var go=GameObject.CreatePrimitive(kind);go.name=label;go.transform.SetParent(transform,false);
            go.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));go.transform.localScale=s;
            Destroy(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=Ink(color);return go;
        }
        private GameObject Box(string name,float x,float y,float z,float w,float h,float d,string color,float yaw=0)
            =>Solid(name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),color,yaw);
        private GameObject Place(string name,float x,float z,float yaw=0,float scale=1,float? level=null,bool reserve=true)
        {
            bool grove=!tour&&(name=="Cherry"||name=="Pine"||name=="Broadleaf");
            if(grove&&name=="Pine")yaw=18+Mathf.Sin(yaw*Mathf.Deg2Rad)*22;
            int variant=grove?Mathf.Abs(Mathf.FloorToInt(x*17+z*31))%3:0;
            string modelKey=grove&&variant>0?name+" grove "+variant:name;
            if(!models.TryGetValue(modelKey,out var model))
            {
                int[] slots;
                Mesh mesh=grove?PaperCraftModels.Grove(name,out slots,variant):PaperCraftModels.Create(name=="Mill House"?"Mill Workshop":name,out slots); meshes.Add(mesh);
                model=(mesh,slots.Select(i=>DistrictPaint(name,i)).ToArray());
                models.Add(modelKey,model);
            }
            var go=Root(name);go.transform.SetPositionAndRotation(new Vector3(x,level??H(x,z),z),Quaternion.Euler(0,yaw,0));
            go.transform.localScale=grove?GroveScale(x,z,scale):Vector3.one*scale;go.AddComponent<MeshFilter>().sharedMesh=model.mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=model.mats;
            if(reserve)plots.Add(renderer.bounds);if(name!="River Bridge")scenery.Add(renderer);
            if(name=="Mill House"){
                if(!models.TryGetValue("Mill Rotor",out var rotor)){
                    var wheelMesh=PaperCraftModels.Create("Mill Rotor",out var slots);meshes.Add(wheelMesh);
                    rotor=(wheelMesh,slots.Select(i=>DistrictPaint(name,i)).ToArray());
                    models.Add("Mill Rotor",rotor);
                }
                var wheel=Root("Waterwheel");wheel.transform.SetParent(go.transform,false);
                wheel.transform.localPosition=PaperCraftModels.WheelHub;
                wheel.AddComponent<MeshFilter>().sharedMesh=rotor.mesh;
                var rim=wheel.AddComponent<MeshRenderer>();rim.sharedMaterials=rotor.mats;
                mills.Add((renderer,rim));
            }
            return go;
        }
        private GameObject Surface(string title,List<Vector3> vertices,List<int> indices,Material m,List<Vector2> uv=null)
        {
            var mesh=new Mesh{name=title};if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);
            if(uv!=null)mesh.SetUVs(0,uv);
            mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var go=Root(title);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=m;return go;
        }
        private TextMeshPro Stamp(string title,Vector3 pos,float size,bool billboard)
        {
            var go=Root("Ink "+title);go.transform.position=pos;var text=go.AddComponent<TextMeshPro>();
            text.font=billboard?GensokyoParty.Quick36.FestivalPrint.Serif(art.Font):GensokyoParty.Quick36.FestivalPrint.Brush(art.Font);text.text=title;text.fontSize=size;text.alignment=TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta=new Vector2(30,4);text.textWrappingMode=TextWrappingModes.NoWrap;
            text.color=billboard?Tint("FFF4CC"):Tint("382D2B");text.enableAutoSizing=false;
            if(billboard){text.fontStyle=FontStyles.Bold;signs.Add(text);}else go.transform.rotation=Quaternion.Euler(90,0,0);
            return text;
        }
        public void Initialize(Play01Art catalog,Vector3[] orderedPoints,string[] orderedIds,string[] nodeKinds,int[] shortcutFrom,int[] shortcutTo,bool grandTour=false)
        {
            tour=grandTour;art=catalog;nodes=orderedPoints;branches=shortcutFrom;exits=shortcutTo;
            cam=Root("Quick36 Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.orthographic=true;
            cam.nearClipPlane=.1f;cam.farClipPlane=260;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Tint("CCDFDE");
            if(FindFirstObjectByType<AudioListener>()==null)cam.gameObject.AddComponent<AudioListener>();
            sun=Root("Paper daylight").AddComponent<Light>();sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(50,-32,0);sun.color=Tint("FFFDF8");sun.intensity=1.12f;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.62f;
            PreparePrint();
            if(tour)BuildTourLandscape(nodes);
            else {
            Terrain(); Districts(); MistRibbons();
            for(int i=0;i<11;i++){
                float x=42+i%4*2.7f,z=-17+i/4*2.1f;
                if(TrailDistance(x,z)>2.1f&&!PlotOverlap(plots,new Vector3(x,0,z),.35f))
                    Foliage(3,x,z,i*47,.82f+.13f*(i%3),null,false);
            }
            PrepareEstateAnchors();
            }
            Board(orderedIds,nodeKinds);
            if(!tour){Grow();DressGround();BakeGroundShade();CardClouds();}
            for(int i=0;i<4;i++)
            {
                actors[i]=Root("Quick pawn "+i).AddComponent<SpriteRenderer>();actors[i].sharedMaterial=Painted("PaperStandee");actors[i].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                shadows[i]=MakeSeatSeal(i);
                SetPawn(i,0,false);
            }
            SetCharacters(new[]{0,2,5,7});Frame(true);
        }
        private void Board(string[] ids,string[] kinds)
        {
            flags=new Transform[nodes.Length];flagOwners=Enumerable.Repeat(-1,nodes.Length).ToArray();flagOpenStarted=Enumerable.Repeat(-1f,nodes.Length).ToArray();
            shortcutCaps=new Renderer[branches.Length];shortcutBars=new Transform[branches.Length];
            for(int i=0;i<nodes.Length;i++)
            {
                var p=nodes[i];var next=nodes[MapNodes[i].Next];
                if(ids[i]=="01"&&ids[(i+1)%nodes.Length]=="N01"){
                    var midpoint=(p+next)*.5f;var along=(next-p).normalized;
                    Road(p,midpoint-along*2.405f,false);Road(midpoint+along*2.405f,next,false);
                }else Road(p,next,false);
                string color="C08A3E", mark="商";string k=kinds[i].ToLowerInvariant();
                if(k.Contains("event")){color="B4503F";mark="事";}
                else if(k.Contains("card")||k.Contains("draw")){color="6D5A93";mark="符";}
                else if(k.Contains("power")||k.Contains("spring")){color="3F8A7E";mark="泉";}
                else if(k=="gate"){color="AF99CF";mark="界";}
                else if(k=="commission"){color="F0BC8D";mark="托";}
                else if(k=="route"){color="D4BB94";mark="路";}
                else if(k=="rest"){color="BED3AA";mark="休";}
                else if(k=="fame"||k.Contains("investigat")||k.Contains("survey")){color="3E6590";mark="查";}
                else if(i==0){color="A93A34";mark="始";}
                bool departure=i==0&&!tour;
                float span=departure?2.12f:1,depth=departure?1.28f:1,yaw=departure?20:0;
                Solid("Tile base "+ids[i],PrimitiveType.Cylinder,p+Vector3.up*.10f,new Vector3(3.50f*span,.10f,3.50f*depth),"4A3F47",yaw);
                Solid("Tile border "+ids[i],PrimitiveType.Cylinder,p+Vector3.up*.21f,new Vector3(3.42f*span,.065f,3.42f*depth),"F0E5CC",yaw);
                Solid("Tile bevel "+ids[i],PrimitiveType.Cylinder,p+Vector3.up*.25f,new Vector3(2.96f*span,.036f,2.96f*depth),color,yaw);
                var glyph=Stamp(mark,p+new Vector3(0,.33f,departure?-1.05f:.06f),19.5f,false);glyph.color=Tint("F6EDD8");

            }
            for(int i=0;i<branches.Length;i++)
            {
                var a=nodes[branches[i]];var b=nodes[exits[i]];var center=(a+b)/2;
                shortcutCaps[i]=Road(a,b,true).GetComponent<Renderer>();
                shortcutBars[i]=Box("Shortcut closed",center.x,.54f,center.z,2.35f,.80f,.32f,"943F40",Quaternion.LookRotation(b-a).eulerAngles.y).transform;
                shortcutBars[i].gameObject.SetActive(false);
            }
        }
        private GameObject Road(Vector3 a,Vector3 b,bool shortcut)
        {
            float yaw=Quaternion.LookRotation(b-a).eulerAngles.y;var c=(a+b)*.5f;
            Box("Path edging",c.x,-.04f,c.z,shortcut?2.3f:2.54f,.16f,(b-a).magnitude,"4F423F",yaw);
            var road=Box("Path surface",c.x,.045f,c.z,shortcut?2.02f:2.26f,.08f,(b-a).magnitude,shortcut?"8FB3A6":"E3D2AC",yaw);
            if(!shortcut){
                if(!materials.TryGetValue("Flagstone",out var stone)){
                    stone=new Material(DistrictPaint("Road",0)){name="Flagstone"};
                    stone.SetColor("_BaseColor",Tint("E2D3AF"));stone.SetFloat("_TextureStrength",.12f);
                    stone.SetTextureScale("_BaseMap",new Vector2(.60f,.65f));
                    materials.Add("Flagstone",stone);
                }
                road.GetComponent<Renderer>().sharedMaterial=stone;
            }
            var dir=(b-a).normalized;var side=Vector3.Cross(Vector3.up,dir);
            for(int j=-1;j<=1;j+=2)
            {
                var v=c+side*(j*.31f);
                Box("Inlaid waymark",v.x,.112f,v.z,.20f,.025f,.85f,shortcut?"426D65":"7D5D47",yaw-j*43);
            }
            return road;
        }
        public void SetEliminated(int seat,bool value){actors[seat].enabled=!value;shadows[seat].gameObject.SetActive(!value);if(seatBadges[seat]!=null)seatBadges[seat].root.gameObject.SetActive(stageBoard&&!value);}
        public void SetCharacters(int[] artIndex){for(int i=0;i<4;i++)actors[i].sprite=art.Chibis[artIndex[i]];}
        public void SetPawn(int seat,int ordinal,bool animate)
        {
            var p=nodes[ordinal]+Vector3.up*.37f;
            if(animate&&destinations[seat]==ordinal)return;
            destinations[seat]=ordinal;
            if(!animate){path[seat].Clear();progress[seat]=0;origin[seat]=foot[seat]=p;return;}
            if(path[seat].Count==0)origin[seat]=foot[seat];path[seat].Enqueue(p);
        }
        public void SetFocus(int seat,bool decision=false,int opponent=-1)
        {
            if(!stageBoard&&!manual&&!overview&&(seat!=active || tour && (aim-foot[seat]).sqrMagnitude>70*70)&&(aim-foot[seat]).sqrMagnitude>22*22)
                aim=foot[seat]+new Vector3(1.5f,1.35f,2.9f);
            active=seat;this.decision=decision;stageOpponent=opponent;
        }
        public void SetOverview(bool value){overview=value;manual=false;}
        // The title and lobby look at the live diorama, not at a painting of it.
        private bool showcase;
        public void SetShowcase(bool enabled,bool figures=true)
        {
            for(int i=0;i<4;i++)if(enabled||showcase){actors[i].forceRenderingOff=enabled&&!figures;foreach(var mark in shadows[i].GetComponentsInChildren<Renderer>(true))mark.forceRenderingOff=enabled&&!figures;}
            if(showcase==enabled)return;
            showcase=enabled;
            if(!enabled&&activeRing!=null)activeRing.enabled=stageBoard;
            if(!enabled&&stageBoard)for(int seat=0;seat<4;seat++)if(seatBadges[seat]!=null)seatBadges[seat].root.gameObject.SetActive(actors[seat].enabled);
        }
        public bool RegionalView => manual;
        public void InspectRegion(Vector3 point,float size)
        {
            manual=true;aim=point;cam.orthographicSize=size;
            cam.transform.rotation=Quaternion.Euler(33,18,0);
        }
        public bool IsOverview => overview;
        public void SetIncident(bool value)
        {
            if(crimson!=null)crimson.gameObject.SetActive(value);
            sun.color=Tint(value?"FFD9E2":"FFFDF8");
            cam.backgroundColor=Tint(value?"D7B5C8":tour?"CCDFDE":"E6DCC6");
        }
        public void SetTourWeather(string weather)
        {
            TourWeatherArt(weather);
            if(weather=="春雪"){sun.color=Tint("D5E9FF"); cam.backgroundColor=Tint("E2EBFA");}
            if(weather=="永夜"){sun.color=Tint("A3ADE8"); cam.backgroundColor=Tint("41496E");}
            if(weather=="红雾")SetIncident(true);
        }
        public void SetShortcuts(bool[] open)
        {
            for(int i=0;i<branches.Length;i++){shortcutBars[i].gameObject.SetActive(!open[i]);shortcutCaps[i].sharedMaterial=Ink(open[i]?"99BBAB":"AE9B94");}
        }
        public void SetOwnership(int ordinal,int seat,int level)
        {
            UpdatePropertyEstate(ordinal,seat,level);
            if(stageBoard){
                var badge=shopBadges[ordinal];
                if(seat<0){if(badge!=null){badge.root.gameObject.SetActive(false);badge.tether.enabled=false;}}
                else {
                    if(badge==null){
                        bool compact=PortraitPresentation;
                        shopBadges[ordinal]=badge=MakeBoardBadge("Shop badge "+MapNodes[ordinal].Id,compact?82:116,compact?34:42,true);
                        if(!compact)badge.caption.fontSize=190;
                        badge.caption.color=Tint("2E2938");
                    }
                    badge.root.gameObject.SetActive(true);
                    badge.caption.text=((char)(65+seat))+(PortraitPresentation?" · "+level:" · Lv."+level);
                    badge.accent.sharedMaterial=Ink(Seat[seat]);
                    for(int rank=0;rank<3;rank++)badge.ranks[rank].GetComponent<Renderer>().sharedMaterial=Ink(rank<level?Seat[seat]:"D9D7CA");
                }
                if(!stageOwnershipFlags){
                    flagOwners[ordinal]=seat;flagOpenStarted[ordinal]=-1;
                    if(flags[ordinal]!=null)flags[ordinal].gameObject.SetActive(false);
                    return;
                }
            }
            bool changed=seat>=0&&(flagOwners[ordinal]!=seat||flags[ordinal]&&
                !Mathf.Approximately(flags[ordinal].localScale.y,.86f+level*.16f));
            if(seat<0){flagOwners[ordinal]=-1;flagOpenStarted[ordinal]=-1;if(flags[ordinal]!=null)flags[ordinal].gameObject.SetActive(false);return;}
            if(!flags[ordinal])
            {
                var p=nodes[ordinal]+new Vector3(-1.12f,0,1.06f);
                var t=Root("Owner flag").transform;t.position=p;flags[ordinal]=t;
                Box("Flagstaff",p.x,1.02f,p.z,.11f,1.9f,.11f,"705847").transform.SetParent(t,true);
                Box("Banner",p.x+.39f,1.58f,p.z,.78f,.53f,.07f,Seat[seat]).transform.SetParent(t,true);
                for(int stripe=0;stripe<3;stripe++)
                    Box("Shop rank",p.x+.19f+.18f*stripe,1.6f,p.z-.052f,.085f,.27f,.035f,"FFF0AF").transform.SetParent(t,true);
            }
            flagOwners[ordinal]=seat;
            var flag=flags[ordinal];flag.gameObject.SetActive(!stageBoard||stageOwnershipFlags);
            for(int stripe=0;stripe<3;stripe++)flag.GetChild(2+stripe).gameObject.SetActive(stripe<level);
            flag.GetChild(1).GetComponent<Renderer>().sharedMaterial=Ink(Seat[seat]);flag.localScale=new Vector3(1,.86f+level*.16f,1);
            if(changed){
                flagOpenStarted[ordinal]=!ReducedMotion&&flag.gameObject.activeSelf?Time.unscaledTime:-1;
                float start=flagOpenStarted[ordinal]>=0?.025f:1;
                SetFlagWidth(flag,start);
            }else if(flagOpenStarted[ordinal]<0){
                SetFlagWidth(flag,1);
            }
        }
        public void SetStageOwnershipFlags(bool enabled)
        {
            stageOwnershipFlags=enabled;
            if(flags==null)return;
            for(int i=0;i<flags.Length;i++)if(flags[i]!=null)flags[i].gameObject.SetActive(flagOwners[i]>=0&&(!stageBoard||enabled));
        }
        public void SetStagePresentation(bool enabled)
        {
            if(stageBoard==enabled)return;
            stageBoard=enabled;
            if(!enabled)foreach(var estate in estates.Values){estate.root.gameObject.SetActive(false);estate.owner=-1;estate.level=0;}
            if(!tour){
                Painted("Quick36Water").SetFloat("_Festival",enabled?1:0);
                if(materials.TryGetValue("Quick36Stream",out var streamPaint))streamPaint.SetFloat("_Festival",enabled?1:0);
                Painted("PigmentLandscape").SetFloat("_Festival",enabled?1:0);
                if(enabled){var meadow=Resources.Load<Texture2D>("Paper11/MeadowCalm");if(!meadow)meadow=Resources.Load<Texture2D>("Paper11/Meadow");Painted("PigmentLandscape").SetTexture("_Meadow",meadow);}
            }
            if(enabled&&shopBadges==null){
                shopBadges=new BoardBadge[nodes.Length];
                regionBadges=new BoardBadge[signs.Count];
                for(int i=0;i<signs.Count;i++){
                    var tag=regionBadges[i]=MakeBoardBadge("District "+signs[i].text,signs[i].text.Length*16+18,24,false);
                    tag.caption.text=signs[i].text;tag.caption.fontSize=146;
                    tag.caption.color=Tint("33292F");tag.accent.sharedMaterial=Ink("F5ECD8");
                    tag.root.gameObject.SetActive(false);
                }
                for(int seat=0;seat<4;seat++){
                    var badge=seatBadges[seat]=MakeBoardBadge("Seat badge "+(char)(65+seat),22,23,false);
                    badge.caption.text=((char)(65+seat)).ToString();badge.caption.fontSize=158;
                    badge.caption.color=Tint("344344");
                    badge.accent.sharedMaterial=Ink(Seat[seat]);
                }
                activeRing=Root("Active node ring").AddComponent<LineRenderer>();
                activeRing.sharedMaterial=Ink("F8EDCD");activeRing.useWorldSpace=true;activeRing.loop=true;
                activeRing.positionCount=48;activeRing.widthMultiplier=.16f;
                activeRing.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for(int i=0;i<flags.Length;i++)if(flags[i]!=null)flags[i].gameObject.SetActive(flagOwners[i]>=0&&(!enabled||stageOwnershipFlags));
            if(shopBadges!=null)foreach(var badge in shopBadges)if(badge!=null){badge.root.gameObject.SetActive(false);badge.tether.enabled=false;}
            for(int seat=0;seat<4;seat++)if(seatBadges[seat]!=null)seatBadges[seat].root.gameObject.SetActive(enabled&&actors[seat].enabled);
            if(activeRing!=null)activeRing.enabled=enabled;
            if(!enabled&&regionBadges!=null)foreach(var tag in regionBadges)tag.root.gameObject.SetActive(false);
        }
        private BoardBadge MakeBoardBadge(string name,float width,float height,bool ranks)
        {
            var badge=new BoardBadge{root=Root(name).transform,size=new Vector2(width,height)};
            Transform Piece(string title,float x,float y,float w,float h,string color,float depth=0){
                var part=Solid(title,PrimitiveType.Cube,Vector3.zero,new Vector3(w,h,.3f),color).transform;
                var renderer=part.GetComponent<Renderer>();renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                part.SetParent(badge.root,false);part.localPosition=new Vector3(x,y,depth);return part;
            }
            bool seatTag=name.StartsWith("Seat badge ",StringComparison.Ordinal);
            Piece("Paper edge",0,0,width+2,height+2,ranks?"345957":seatTag?"9D947C":"3E343C",.3f);
            if(ranks||seatTag)Piece("Paper face",0,0,width,height,"F2E9D3");
            else Piece("Pin",0,-height*.5f-1,6,6,"3E343C",.3f).localRotation=Quaternion.Euler(0,0,45);
            badge.accent=Piece("Seat pattern",0,ranks||seatTag?height*.5f-3:0,width,seatTag?6:ranks?4:height,"B23648",-.2f).GetComponent<Renderer>();
            if(ranks){
                float houseX=-width*.34f;
                Piece("House walls",houseX,-2,12,10,"AE3930",-.25f);
                var leftRoof=Piece("House roof left",houseX-4,4,10,3,"493748",-.25f);
                leftRoof.localRotation=Quaternion.Euler(0,0,32);
                var rightRoof=Piece("House roof right",houseX+4,4,10,3,"493748",-.25f);
                rightRoof.localRotation=Quaternion.Euler(0,0,-32);
                Piece("House door",houseX,-3,3,5,"FFD584",-.3f);
            }
            float contentX=ranks?(width<100?12:18):0;
            var ink=Root("Badge caption");ink.transform.SetParent(badge.root,false);ink.transform.localPosition=new Vector3(contentX,ranks?2:0,-.4f);
            badge.caption=ink.AddComponent<TextMeshPro>();badge.caption.font=GensokyoParty.Quick36.FestivalPrint.Serif(art.Font);badge.caption.fontSize=135;
            badge.caption.color=Tint("193F3D");badge.caption.alignment=TextAlignmentOptions.Center;
            badge.caption.textWrappingMode=TextWrappingModes.NoWrap;
            // TMP's line box includes ascender and descender space outside the painted glyph.
            badge.caption.rectTransform.sizeDelta=new Vector2(ranks?width-(width<100?24:36):width,Mathf.Max(32,height));
            if(ranks){
                badge.ranks=new Transform[3];
                for(int i=0;i<3;i++)badge.ranks[i]=Piece("Level "+(i+1),contentX+(i-1)*8,-height*.5f+4,6,3,"D9D7CA",-.2f);
                badge.tether=Root(name+" tether").AddComponent<LineRenderer>();badge.tether.sharedMaterial=Ink("668A7C");
                badge.tether.useWorldSpace=true;badge.tether.positionCount=2;badge.tether.enabled=false;
                badge.tether.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return badge;
        }
        private float MarkPixel => 2*cam.orthographicSize/Mathf.Max(1,cam.pixelHeight);
        private void FaceBadge(BoardBadge badge,Vector3 position)
        {
            // Orthographic projection preserves the node anchor while foreground art cannot hide the callout.
            var screen=cam.WorldToScreenPoint(position);screen.z=2;
            badge.root.SetPositionAndRotation(cam.ScreenToWorldPoint(screen),cam.transform.rotation);
            badge.root.localScale=Vector3.one*MarkPixel;
        }
        private void PositionBoardMarks()
        {
            if(!stageBoard)return;
            if(showcase){
                foreach(var tag in regionBadges)tag.root.gameObject.SetActive(false);
                foreach(var tag in seatBadges)if(tag!=null)tag.root.gameObject.SetActive(false);
                if(activeRing!=null)activeRing.enabled=false;
                return;
            }
            var occupied=markBounds;occupied.Clear();
            var view=cam.pixelRect;
            if(PortraitPresentation){
                occupied.Add(new Rect(view.xMax-69,view.yMax-112,69,112));
                occupied.Add(new Rect(view.xMin,view.yMax-48,Mathf.Max(0,view.width-69),48));
            }else{
                float scale=view.width/1600;
                occupied.Add(new Rect(view.xMin,view.yMax-65*scale,360*scale,65*scale));
                occupied.Add(new Rect(view.xMax-495*scale,view.yMax-65*scale,495*scale,65*scale));
                occupied.Add(new Rect(ControlsOnRight?view.xMax-390*scale:view.xMin,view.yMin,390*scale,288*scale));
            }
            Rect BadgeRect(BoardBadge badge){
                var p=cam.WorldToScreenPoint(badge.root.position);var size=badge.size+new Vector2(6,6);
                return new Rect(p.x-size.x*.5f,p.y-size.y*.5f,size.x,size.y);
            }
            for(int seat=0;seat<4;seat++){
                FaceBadge(seatBadges[seat],seatBadgeAnchors[seat]);
                if(!actors[seat].enabled)continue;
                occupied.Add(BadgeRect(seatBadges[seat]));
                var bounds=actors[seat].bounds;
                var center=cam.WorldToScreenPoint(bounds.center);
                float w=Mathf.Max(bounds.size.x,bounds.size.z)/MarkPixel+6,h=bounds.size.y/MarkPixel+6;
                occupied.Add(new Rect(center.x-w*.5f,center.y-h*.5f,w,h));
            }
            ReserveRoofs();
            for(int ordinal=0;ordinal<shopBadges.Length;ordinal++){
                var badge=shopBadges[ordinal];if(badge==null||!badge.root.gameObject.activeSelf)continue;
                // Screen-sized paper callouts keep the tile visible and avoid character labels.
                var anchor=nodes[ordinal]+Vector3.up*.43f;
                var start=cam.WorldToScreenPoint(anchor);start.z=2.2f;
                if(!view.Contains(start)){
                    // A tag first shown off screen still needs its pixel scale, or it fills the board at world size.
                    badge.root.localScale=Vector3.one*MarkPixel;
                    badge.root.position=cam.ScreenToWorldPoint(new Vector3(view.xMin-120,view.yMin-120,2));
                    badge.tether.enabled=false;continue;
                }
                PlaceCallout(badge,start,-24,false);
                badge.tether.enabled=true;badge.tether.widthMultiplier=1.1f*MarkPixel;
                badge.tether.SetPosition(0,cam.ScreenToWorldPoint(start));badge.tether.SetPosition(1,badge.root.position);
            }
            float impact=ReducedMotion?0:landing[active]/.18f;
            float radius=2.03f+.32f*impact+(ReducedMotion?0:.09f*Mathf.Sin(Time.unscaledTime*3));
            activeRing.widthMultiplier=Mathf.Max(2.5f*MarkPixel,(decision?.23f:.15f)+impact*.13f);
            for(int i=0;i<48;i++){
                float angle=i*Mathf.PI/24;
                activeRing.SetPosition(i,new Vector3(foot[active].x+Mathf.Cos(angle)*radius,.39f,foot[active].z+Mathf.Sin(angle)*radius));
            }
            activeRing.sharedMaterial=Ink(decision?"FFE68C":Seat[active]);
            PositionRouteMarks(occupied);
            for(int i=0;i<regionBadges.Length;i++){
                var tag=regionBadges[i];
                bool show=overview&&!manual&&PlaceCallout(tag,cam.WorldToScreenPoint(signs[i].transform.position),12,true);
                if(tag.root.gameObject.activeSelf!=show)tag.root.gameObject.SetActive(show);
            }
        }
        // Reserve screen pixels, not world units: a label must fit even on a narrow portrait map.
        private bool PlaceCallout(BoardBadge tag,Vector2 anchor,float offset,bool optional)
        {
            var view=cam.pixelRect;
            if(optional&&!view.Contains(anchor))return false;
            var size=tag.size+new Vector2(8,8);
            var half=size*.5f;
            float best=float.PositiveInfinity;
            Rect chosen=default;
            for(int j=-2;j<=2;j++)for(int i=-1;i<=1;i++){
                var pos=new Vector2(Mathf.Clamp(anchor.x+i*size.x*.84f,view.xMin+half.x,view.xMax-half.x),
                    Mathf.Clamp(anchor.y+offset+j*size.y,view.yMin+half.y,view.yMax-half.y));
                var area=new Rect(pos-half,size);
                float cost=(pos-anchor-Vector2.up*offset).sqrMagnitude;
                if(!optional&&area.Contains(anchor))cost+=12000;
                foreach(var other in markBounds)if(area.Overlaps(other))cost+=30000;
                if(cost<best){best=cost;chosen=area;}
            }
            if(optional&&best>(PortraitPresentation?1500:7500))return false;
            markBounds.Add(chosen);
            FaceBadge(tag,cam.ScreenToWorldPoint(new Vector3(chosen.center.x,chosen.center.y,2)));
            return true;
        }
        private void LateUpdate()
        {
            if(!cam)return;
            float dt=Time.unscaledDeltaTime;
            for(int i=0;i<4;i++)
            {
                float bounce=0;
                if(path[i].Count!=0)
                {
                    progress[i]=Mathf.Min(1,progress[i]+dt/(Fast?.075f:.30f));
                    var end=path[i].Peek();foot[i]=Vector3.Lerp(origin[i],end,progress[i]);
                    actors[i].flipX=Vector3.Dot(end-origin[i],cam.transform.right)<0;
                    bounce=Mathf.Sin(Mathf.PI*progress[i]);
                    if(progress[i]>=1){origin[i]=end;path[i].Dequeue();progress[i]=0;landing[i]=.18f;if(path[i].Count==0&&!ReducedMotion)Pulse("land",i);}
                }
                int count=0,slot=0;
                for(int seat=0;seat<4;seat++)
                {
                    if(!actors[seat].enabled||(foot[seat]-foot[i]).sqrMagnitude>1f)continue;
                    if(seat<i)slot++;
                    count++;
                }
                bool cluster=count>1;
                float spacing=stageBoard?Mathf.Max(2.35f,40*MarkPixel):2.02f;
                var footPos=foot[i]+cam.transform.right*((slot-(count-1)*.5f)*spacing);
                shadows[i].position=new Vector3(footPos.x,.353f,footPos.z);
                var sprite=actors[i];sprite.transform.rotation=Quaternion.Euler(15,cam.transform.eulerAngles.y,0);
                float height=cluster?(i==active?3.35f:2.78f):3.8f;
                if(stageBoard)height=Mathf.Max(height*(i==active?1.26f:1.08f),(cluster?i==active?49:40:51)*MarkPixel);
                float h=height/sprite.sprite.bounds.size.y;
                float reaction=!ReducedMotion&&i==reactionSeat?Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.unscaledTime-burstStarted)/.65f)):0;
                bounce+=reaction*(burstStyle==4?.18f:burstStyle==5?1.65f:.72f);
                if(i==reactionSeat&&reaction>0){
                    if(burstStyle==4)footPos+=cam.transform.right*reaction*1.05f;
                    if(burstStyle==7)sprite.transform.rotation*=Quaternion.Euler(0,0,-19*reaction);
                    if(burstStyle==5)sprite.transform.rotation*=Quaternion.Euler(0,reaction*95,0);
                }
                sprite.transform.rotation*=Quaternion.Euler(0,0,reaction*(burstStyle==2?-11:8));
                landing[i]=Mathf.Max(0,landing[i]-dt);
                float squash=ReducedMotion||!stageBoard?0:.105f*Mathf.Sin(Mathf.PI*landing[i]/.18f);
                if(ReducedMotion)bounce=0;
                float breath=ReducedMotion?0:.021f*Mathf.Sin(Time.unscaledTime*2.8f+i);
                if(stageBoard&&!ReducedMotion)sprite.transform.rotation*=Quaternion.Euler(0,0,(sprite.flipX?5:-5)*bounce);
                sprite.transform.localScale=new Vector3(h*(1-.13f*bounce+squash),h*(1+breath-squash),h);
                float baseWidth=stageBoard?Mathf.Max(i==active?1.55f:1.28f,20*MarkPixel):1.22f;
                shadows[i].localScale=new Vector3(baseWidth,.025f,baseWidth*.72f);
                sprite.transform.position=footPos+Vector3.up*(.66f*bounce)-sprite.transform.TransformVector(new Vector3(0,sprite.sprite.bounds.min.y,0));
                sprite.sortingOrder=i==active?5:1;
                if(stageBoard)seatBadgeAnchors[i]=footPos+cam.transform.up*(height*.96f+.66f*bounce+18*MarkPixel);
            }
            var mouse=Mouse.current;
            if(mouse!=null && mouse.middleButton.isPressed){manual=true;var d=mouse.delta.ReadValue();aim-=(cam.transform.right*d.x+Vector3.Cross(cam.transform.right,Vector3.up)*d.y*1.6f)*cam.orthographicSize*2/Mathf.Max(1,Screen.height);}
            if(mouse!=null&&Mathf.Abs(mouse.scroll.ReadValue().y)>.01f){manual=true;cam.orthographicSize=Mathf.Clamp(cam.orthographicSize-mouse.scroll.ReadValue().y*.02f,8,55);}
            Frame(false);
            PositionBoardMarks();
        }
        private void Frame(bool snap)
        {
            float t=snap||ReducedMotion?1:1-Mathf.Exp(-Time.unscaledDeltaTime*6.5f);
            var rotation=Quaternion.Euler(overview?44:36,overview?12:20,0);
            if(showcase&&!tour){
                float drift=ReducedMotion?0:Mathf.Sin(Time.unscaledTime*.09f);
                RenderSettings.fogStartDistance=68;RenderSettings.fogEndDistance=170;
                aim=new Vector3(12.5f+drift*2.2f,1.5f,8.5f+drift*.8f);cam.orthographicSize=11.8f;cam.transform.rotation=Quaternion.Euler(36,20,0);
                cam.transform.position=aim-cam.transform.forward*34;
                foreach(var renderer in scenery)if(renderer)renderer.enabled=true;
                foreach(var mill in mills)if(!ReducedMotion)mill.wheel.transform.Rotate(Vector3.right,Time.unscaledDeltaTime*21,Space.Self);
                foreach(var label in signs)label.gameObject.SetActive(false);
                return;
            }
            RenderSettings.fogStartDistance=overview?145:68;
            RenderSettings.fogEndDistance=overview?245:170;
            if(!manual)
            {
                var overviewCenter=new Vector3(34,2,33);
                if(tour){
                    var ordinal=destinations[active];
                    int first=ordinal>=GrandTourBoard.Netherworld?GrandTourBoard.Netherworld:GrandTourBoard.Underground;
                    overviewCenter=ordinal>=GrandTourBoard.Underground?(nodes[first]+nodes[first+6])*.5f+Vector3.up:new Vector3(3,2,4);
                }
                var target=overview?overviewCenter:foot[active]+new Vector3(decision?3:1.5f,1.35f,2.9f);
                float size=tour&&overview?(destinations[active]>=GrandTourBoard.Netherworld?30:destinations[active]>=GrandTourBoard.Underground?25:Mathf.Max(65,86/Mathf.Max(.7f,cam.aspect))):overview?Mathf.Max(43f,64f/Mathf.Max(.7f,cam.aspect)):decision?10.8f:12.8f;
                if(stageBoard&&!overview)StageCameraFrame(rotation,out target,out size);
                aim=Vector3.Lerp(aim,target,t);
                cam.orthographicSize=Mathf.Lerp(cam.orthographicSize,size,t);cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,rotation,t);
            }
            // Follow inside the 50 m shadow range, retreat as the orthographic view widens.
            float distance=overview?105:stageBoard?Mathf.Clamp(cam.orthographicSize*1.45f+8,34,105):42;
            cam.transform.position=aim-cam.transform.forward*distance;
            if(tour)PositionTourSnow();
            UpdateSightline();
            foreach(var mill in mills){
                mill.wheel.enabled=mill.house.enabled;
                if(!ReducedMotion)mill.wheel.transform.Rotate(Vector3.right,Time.unscaledDeltaTime*21,Space.Self);
            }
            foreach(var label in signs){label.gameObject.SetActive(!stageBoard&&overview&&!manual);if(overview)label.transform.rotation=cam.transform.rotation;}
        }
        private void StageCameraFrame(Quaternion rotation,out Vector3 target,out float size)
        {
            var inverse=Quaternion.Inverse(rotation);
            var bounds=new Bounds(inverse*foot[active],Vector3.zero);
            if(PortraitPresentation){
                bounds.Encapsulate(inverse*(foot[active]+Vector3.up*6));
                bounds.Encapsulate(inverse*(foot[active]-rotation*Vector3.right*6));
                bounds.Encapsulate(inverse*(foot[active]+rotation*Vector3.right*6));
                int ahead=destinations[active];
                for(int i=0;i<stageAhead.Length;i++){ahead=MapNodes[ahead].Next;stageAhead[i]=ahead;if(i<2&&stageOpponent<0)bounds.Encapsulate(inverse*(nodes[ahead]+Vector3.up));}
                if(stageOpponent>=0)bounds.Encapsulate(inverse*(foot[stageOpponent]+Vector3.up*3));
                foreach(int end in routeEnds)if(end>=0)bounds.Encapsulate(inverse*(nodes[end]+Vector3.up*2));
                size=Mathf.Max(9,Mathf.Max(bounds.extents.y/.76f,bounds.extents.x/(.82f*cam.aspect))+2);
                target=rotation*bounds.center;return;
            }
            // Fit the actual subject and six authoritative Next links, leaving the lower-left actions clear.
            bounds.Encapsulate(inverse*(foot[active]+rotation*Vector3.right*5));
            bounds.Encapsulate(inverse*(foot[active]-rotation*Vector3.right*5));
            bounds.Encapsulate(inverse*(foot[active]+Vector3.up*5));
            int node=destinations[active];
            for(int i=0;i<stageAhead.Length;i++){
                node=MapNodes[node].Next;stageAhead[i]=node;
                if(stageOpponent<0)bounds.Encapsulate(inverse*(nodes[node]+Vector3.up));
            }
            if(stageOpponent>=0){
                bounds.Encapsulate(inverse*foot[stageOpponent]);
                bounds.Encapsulate(inverse*(foot[stageOpponent]+Vector3.up*5));
            }else foreach(int end in routeEnds)if(end>=0)bounds.Encapsulate(inverse*(nodes[end]+Vector3.up*2));
            size=Mathf.Max(stageOpponent>=0?14:15,Mathf.Max(bounds.extents.y/.76f,bounds.extents.x/(.70f*cam.aspect))+1.5f);
            target=rotation*(bounds.center-new Vector3(.18f*size*cam.aspect,0,0));
        }
        private void OnDestroy(){ReleasePrint();if(groundShade)Destroy(groundShade);if(waterDepthWash)Destroy(waterDepthWash);foreach(var m in meshes)Destroy(m);foreach(var m in materials.Values)Destroy(m);}
    }
}
