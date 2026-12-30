// SPDX-License-Identifier: CC0-1.0
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        readonly Mesh[] foliagePanels=new Mesh[4];
        GameObject Foliage(int type,float x,float z,float yaw,float scale,float? level,bool reserve)
        {
            if(type<3)return Place(type==0?"Cherry":type==1?"Pine":"Bamboo",x,z,yaw,scale,level,reserve);
            var mat=Painted("Woodcut");
            if(!mat.mainTexture)mat.mainTexture=Resources.Load<Texture2D>("Paper11/Woodland");
            if(!foliagePanels[type]){
                float u=(type%2)*.5f,v=(1-type/2)*.5f;
                var mesh=new Mesh{name="Printed plant "+type};
                mesh.vertices=new[]{new Vector3(-.5f,0,0),new Vector3(-.5f,1,0),new Vector3(.5f,1,0),new Vector3(.5f,0,0)};
                mesh.uv=new[]{new Vector2(u+.002f,v+.004f),new Vector2(u+.002f,v+.497f),new Vector2(u+.498f,v+.497f),new Vector2(u+.498f,v+.004f)};
                mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();
                foliagePanels[type]=mesh;meshes.Add(mesh);
            }
            var go=Root("Painted woodland "+type);
            go.transform.SetPositionAndRotation(new Vector3(x,(level??H(x,z))-.15f,z),Quaternion.Euler(18,16+8*Mathf.Sin(yaw),0));
            float height=scale*(type==3?1.35f:type==0?5.9f:type==1?5.25f:4.1f);
            go.transform.localScale=new Vector3(height*(Mathf.Sin(x+z)>0?1:-1),height,1);
            go.AddComponent<MeshFilter>().sharedMesh=foliagePanels[type];
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            if(reserve)plots.Add(renderer.bounds);scenery.Add(renderer);
            return go;
        }
    }
}
