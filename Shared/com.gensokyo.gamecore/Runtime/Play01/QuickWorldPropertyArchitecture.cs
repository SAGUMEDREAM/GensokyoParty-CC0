// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private sealed class PropertyEstate
        {
            public Transform root;
            public MeshFilter model;
            public Renderer ownerBanner;
            public int owner=-1,level;
            public float animationStarted=-1,animationFrom=1;
        }

        private readonly Dictionary<int,PropertyEstate> estates=new Dictionary<int,PropertyEstate>();
        private readonly Dictionary<int,Vector3> estateAnchors=new Dictionary<int,Vector3>();
        private readonly List<Bounds> estateFootprints=new List<Bounds>();
        private readonly Dictionary<(int type,int level),(Mesh mesh,Material[] materials)> estateModels=
            new Dictionary<(int,int),(Mesh,Material[])>();

        // Offsets keep the board disc free, including the three shortcut corners.
        private static readonly Dictionary<string,(int style,float x,float z,float yaw)> Lots=new Dictionary<string,(int,float,float,float)>{
            {"01",(1,-1.7f,-3,8)},{"N01",(2,-2.65f,-3.3f,-14)},{"02",(0,2.4f,2.6f,8)},
            {"04",(1,-3,.4f,10)},{"05",(1,3,.6f,-14)},{"07",(0,3,1,6)},
            {"N07",(1,-3,.5f,-12)},{"08",(0,-3,.4f,8)},{"10",(2,-2.9f,-3,-12)},
            {"11",(0,-2.8f,2.9f,8)},{"13",(0,3,.6f,8)},{"14",(1,-2,-3,-8)},
            {"N14",(2,-2,-3,-12)},{"16",(1,3,.4f,6)},{"17",(0,-3,.6f,8)},
            {"19",(0,2.5f,-3,6)},{"20",(0,3,.6f,8)},{"21",(1,-3,1,-10)},
            {"N21",(1,2.85f,-1.7f,6)},{"22",(0,3,.5f,6)}
        };

        private void PrepareEstateAnchors()
        {
            estateAnchors.Clear();
            estateFootprints.Clear();
            var occupied=new List<Bounds>(plots);
            var lots=Enumerable.Range(0,MapNodes.Length)
                .Where(i=>MapNodes[i].Kind=="property"&&Lots.ContainsKey(MapNodes[i].Id))
                .Select(i=>{
                    var lot=Lots[MapNodes[i].Id];float width=lot.style==2?4.0f:3.25f,depth=lot.style==2?3.65f:3.05f;
                    var bounds=new Bounds(nodes[i]+new Vector3(lot.x,2.7f,lot.z),new Vector3(width,5.8f,depth));
                    int conflicts=scenery.Count(r=>r&&HorizontalOverlap(bounds,r.bounds,2.4f))+occupied.Count(b=>HorizontalOverlap(bounds,b,.25f));
                    return (ordinal:i,lot,conflicts);
                }).OrderByDescending(v=>v.conflicts).ThenBy(v=>v.ordinal).ToArray();
            foreach(var item in lots){
                int ordinal=item.ordinal;var node=MapNodes[ordinal];var lot=item.lot;
                float width=lot.style==2?4.0f:3.25f,depth=lot.style==2?3.65f:3.05f;
                var candidates=new List<(Vector3 point,Bounds bounds,float score)>();
                for(int ring=0;ring<24;ring++){
                    float radius=ring==0?0:2.2f+ring*.48f;
                    for(int spoke=0;spoke<(ring==0?1:24);spoke++){
                        float angle=spoke*Mathf.PI*2/24;
                        float x=nodes[ordinal].x+lot.x+(ring==0?0:Mathf.Cos(angle)*radius);
                        float z=nodes[ordinal].z+lot.z+(ring==0?0:Mathf.Sin(angle)*radius);
                        float yaw=lot.yaw*Mathf.Deg2Rad,c=Mathf.Abs(Mathf.Cos(yaw)),s=Mathf.Abs(Mathf.Sin(yaw));
                        var point=new Vector3(x,Mathf.Max(-.17f,H(x,z))-.04f,z);
                        var bounds=new Bounds(point+Vector3.up*2.7f,new Vector3(width*c+depth*s,5.8f,width*s+depth*c));
                        float road=TrailDistance(x,z);
                        if(road<2.35f||occupied.Any(b=>HorizontalOverlap(bounds,b,.25f)))continue;
                        if(scenery.Any(r=>r&&HorizontalOverlap(bounds,r.bounds,2.4f)))continue;
                        float nearest=MapNodes.Where((_,i)=>i!=ordinal).Min(n=>Vector2.Distance(new Vector2(x,z),new Vector2(n.X,n.Z)));
                        if(nearest<3.7f)continue;
                        float dx=x-(nodes[ordinal].x+lot.x),dz=z-(nodes[ordinal].z+lot.z);
                        candidates.Add((point,bounds,dx*dx+dz*dz+Mathf.Max(0,3.8f-road)*8));
                    }
                }
                if(candidates.Count==0){
                    float x=nodes[ordinal].x+lot.x,z=nodes[ordinal].z+lot.z;
                    var point=new Vector3(x,Mathf.Max(-.17f,H(x,z))-.04f,z);
                    candidates.Add((point,new Bounds(point+Vector3.up*2.7f,new Vector3(width,5.8f,depth)),10000));
                }
                var chosen=candidates.OrderBy(c=>c.score).First();
                estateAnchors[ordinal]=chosen.point;occupied.Add(chosen.bounds);
                estateFootprints.Add(chosen.bounds);
                var reserve=chosen.bounds;reserve.Expand(new Vector3(1.2f,0,1.2f));plots.Add(reserve);
            }
        }

        private bool TreeCanopyClearsEstate(float x,float z,string species,float scale,float inputYaw)
        {
            float yaw=inputYaw;
            float width=8.5f*scale,depth=8.5f*scale;
            bool grove=!tour&&(species=="Broadleaf"||species=="Cherry"||species=="Pine");
            if(grove&&species=="Pine")yaw=18+Mathf.Sin(inputYaw*Mathf.Deg2Rad)*22;
            int variant=grove?Mathf.Abs(Mathf.FloorToInt(x*17+z*31))%3:0;
            string modelKey=variant>0?species+" grove "+variant:species;
            if(models.TryGetValue(modelKey,out var model)){
                var size=grove?Vector3.Scale(model.mesh.bounds.size,GroveScale(x,z,scale)):model.mesh.bounds.size*scale;
                float c=Mathf.Abs(Mathf.Cos(yaw*Mathf.Deg2Rad)),s=Mathf.Abs(Mathf.Sin(yaw*Mathf.Deg2Rad));
                width=size.x*c+size.z*s;depth=size.x*s+size.z*c;
            }
            var crown=new Bounds(new Vector3(x,0,z),new Vector3(width,0,depth));
            return !estateFootprints.Any(footprint=>HorizontalOverlap(crown,footprint,2.4f));
        }

        private static bool HorizontalOverlap(Bounds a,Bounds b,float padding)
            =>a.min.x<b.max.x+padding&&a.max.x>b.min.x-padding&&a.min.z<b.max.z+padding&&a.max.z>b.min.z-padding;

        public string PropertyPlacementReport(int ordinal)
        {
            var node=MapNodes[ordinal];
            if(!estateAnchors.TryGetValue(ordinal,out var point))return node.Id+"|unresolved";
            var lot=Lots[node.Id];float width=lot.style==2?4.0f:3.25f,depth=lot.style==2?3.65f:3.05f;
            float road=TrailDistance(point.x,point.z);
            var bounds=new Bounds(point+Vector3.up*2.7f,new Vector3(width,5.8f,depth));
            var overlaps=scenery.Where(r=>r&&HorizontalOverlap(bounds,r.bounds,2.4f)).Select(r=>r.name).ToArray();
            var target=estates.TryGetValue(ordinal,out var estate)&&estate.model
                ?estate.model.GetComponent<Renderer>().bounds.center+Vector3.up*(estate.model.GetComponent<Renderer>().bounds.extents.y*.68f)
                :point+Vector3.up*2.6f;
            var pixel=cam.WorldToScreenPoint(target);var ray=cam.ScreenPointToRay(pixel);
            float sightDepth=Vector3.Dot(target-ray.origin,cam.transform.forward);
            var blockers=scenery.Where(r=>r&&r.enabled&&r.bounds.IntersectRay(ray,out float entry)&&entry<sightDepth-.35f&&SceneryOccludes(r,ray,sightDepth-.35f)).Select(r=>r.name).ToArray();
            var hidden=scenery.Where(r=>r&&!r.enabled&&r.bounds.IntersectRay(ray,out float entry)&&entry<sightDepth-.35f&&SceneryOccludes(r,ray,sightDepth-.35f)).Select(r=>r.name).ToArray();
            string modelState="missing";
            if(estate!=null&&estate.model){
                var renderer=estate.model.GetComponent<Renderer>();var b=renderer.bounds;
                modelState=string.Join(",",estate.root.gameObject.activeSelf,renderer.enabled,estate.model.sharedMesh?estate.model.sharedMesh.name:"null",
                    estate.model.sharedMesh?estate.model.sharedMesh.bounds.size.ToString():"0",b.center.ToString(),b.size.ToString(),estate.root.localScale.ToString());
            }
            return string.Join("|",new[]{node.Id,node.Name,lot.style.ToString(),point.x.ToString("F2"),point.y.ToString("F2"),point.z.ToString("F2"),road.ToString("F2"),overlaps.Length.ToString(),string.Join(",",overlaps),blockers.Length.ToString(),string.Join(",",blockers),pixel.x.ToString("F0"),pixel.y.ToString("F0"),hidden.Length.ToString(),string.Join(",",hidden),modelState});
        }

        private void UpdatePropertyEstate(int ordinal,int seat,int level)
        {
            var node=MapNodes[ordinal];
            if(tour||node.Kind!="property"||!Lots.TryGetValue(node.Id,out var lot))return;
            if(seat<0||level<1||!stageBoard){
                if(estates.TryGetValue(ordinal,out var old)){
                    old.owner=-1;old.level=0;old.root.gameObject.SetActive(false);
                }
                return;
            }

            int type=lot.style;
            if(!estates.TryGetValue(ordinal,out var estate)){
                estate=new PropertyEstate();
                estate.root=Root("Property estate "+node.Id+" "+node.Name).transform;
                estate.root.gameObject.SetActive(false);
                estate.model=estate.root.gameObject.AddComponent<MeshFilter>();
                estate.root.gameObject.AddComponent<MeshRenderer>();
                estate.ownerBanner=MakeEstateBanner(estate.root);
                estates.Add(ordinal,estate);
            }
            if(estate.owner==seat&&estate.level==level)return;
            bool rebuild=estate.level!=level;
            var key=(type,level);
            if(rebuild&&!estateModels.ContainsKey(key)){
                Mesh mesh=PaperCraftModels.CreatePropertyEstate(type,level,out var slots);
                var model=(mesh,slots.Select(i=>DistrictPaint("Market Shop",i)).ToArray());
                estateModels.Add(key,model);meshes.Add(mesh);
            }
            if(rebuild){
                var model=estateModels[key];
                estate.model.sharedMesh=model.mesh;
                estate.root.GetComponent<MeshRenderer>().sharedMaterials=model.materials;
            }

            var point=nodes[ordinal];
            var center=estateAnchors.TryGetValue(ordinal,out var anchor)?anchor:point+new Vector3(lot.x,0,lot.z);
            if(!estateAnchors.ContainsKey(ordinal))center.y=Mathf.Max(-.17f,H(center.x,center.z))-.04f;
            estate.root.SetPositionAndRotation(center,Quaternion.Euler(0,lot.yaw,0));
            if(estate.root.Find("Estate approach "+node.Id)==null)BuildEstateWalk(estate.root,ordinal);
            estate.ownerBanner.sharedMaterial=Ink(Seat[seat]);
            if(rebuild){
                estate.animationFrom=estate.owner<0?.10f:.84f;
                estate.animationStarted=ReducedMotion?-1:Time.unscaledTime;
                estate.root.localScale=Vector3.one*(estate.animationStarted<0?1:estate.animationFrom);
            }
            estate.owner=seat;estate.level=level;estate.root.gameObject.SetActive(true);
        }

        private void BuildEstateWalk(Transform parent,int ordinal)
        {
            var house=parent.position;var tile=nodes[ordinal];
            var direction=new Vector2(tile.x-house.x,tile.z-house.z).normalized;
            float length=Vector2.Distance(new Vector2(tile.x,tile.z),new Vector2(house.x,house.z))-2.0f;
            if(length<.7f)return;
            var side=new Vector2(-direction.y,direction.x)*.24f;
            int count=Mathf.Clamp(Mathf.CeilToInt(length/.65f),1,7);
            var vertices=new List<Vector3>(count*4);var triangles=new List<int>(count*6);
            for(int i=0;i<count;i++){
                float t=(i+.5f)/count;
                var center=new Vector2(house.x+direction.x*(1.55f+length*t),house.z+direction.y*(1.55f+length*t));
                float half=Mathf.Min(.24f,length/count*.34f);
                Vector2 a=center-direction*half-side,b=center+direction*half-side,c=center+direction*half+side,d=center-direction*half+side;
                int start=vertices.Count;
                foreach(var p in new[]{a,b,c,d})vertices.Add(parent.InverseTransformPoint(new Vector3(p.x,H(p.x,p.y)+.045f,p.y)));
                triangles.AddRange(new[]{start,start+2,start+1,start,start+3,start+2});
            }
            var mesh=new Mesh{name="Estate approach "+MapNodes[ordinal].Id};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
            var walk=Root("Estate approach "+MapNodes[ordinal].Id);walk.transform.SetParent(parent,false);
            walk.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=walk.AddComponent<MeshRenderer>();renderer.sharedMaterial=Ink("B9A880");
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        private void UpdateEstateArchitecture(float now)
        {
            foreach(var estate in estates.Values){
                if(estate.animationStarted<0||!estate.root.gameObject.activeSelf)continue;
                float t=ReducedMotion?1:Mathf.Clamp01((now-estate.animationStarted)/.68f);
                float eased=1-Mathf.Pow(1-t,3);
                estate.root.localScale=Vector3.one*Mathf.Lerp(estate.animationFrom,1,eased);
                if(t>=1)estate.animationStarted=-1;
            }
        }

        private Renderer MakeEstateBanner(Transform parent)
        {
            Renderer Part(string name,Vector3 position,Vector3 size,string color)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name=name;part.transform.SetParent(parent,false);part.transform.localPosition=position;
                part.transform.localScale=size;
                Destroy(part.GetComponent<Collider>());
                var renderer=part.GetComponent<Renderer>();renderer.sharedMaterial=Ink(color);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;return renderer;
            }
            Part("Estate pennant pole",new Vector3(1.19f,1,-.82f),new Vector3(.055f,2,.055f),"705847");
            return Part("Estate owner pennant",new Vector3(1.42f,1.58f,-.82f),new Vector3(.46f,.78f,.045f),Seat[0]);
        }

        private void ReserveRoofs()
        {
            foreach(var estate in estates.Values){
                if(estate.owner<0)continue;
                var p=cam.WorldToScreenPoint(estate.root.position+Vector3.up*(1.15f+.45f*(estate.level-1)));
                float w=1.65f/MarkPixel,h=(1.45f+.38f*(estate.level-1))/MarkPixel;
                markBounds.Add(new Rect(p.x-w,p.y-h,w*2,h*2));
            }
        }
    }
}
