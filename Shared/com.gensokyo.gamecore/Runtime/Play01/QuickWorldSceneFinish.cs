// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private static Vector3 GroveScale(float x,float z,float scale)=>scale*new Vector3(
            .93f+.14f*Mathf.PerlinNoise(x*.71f+3,z*.69f),.97f+.06f*Mathf.PerlinNoise(x*.53f,z*.67f+19),.94f+.12f*Mathf.PerlinNoise(x*.83f+13,z*.57f));
        private Material GroundWash(string key,string hex,float alpha)
        {
            if(materials.TryGetValue(key,out var mat))return mat;
            mat=new Material(Resources.Load<Shader>("Paper11/GroundWash")){name=key};
            var color=Tint(hex);color.a=alpha;mat.SetColor("_Color",color);materials.Add(key,mat);return mat;
        }

        private Transform MakeSeatSeal(int seat)
        {
            var mat=GroundWash("Seat ink "+seat,Seat[seat],1);mat.SetFloat("_Style",1);
            var vertices=new List<Vector3>{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
            var go=Surface("Seat seal "+seat,vertices,new List<int>{0,1,2,0,2,3},mat,
                new List<Vector2>{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});
            go.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void DressGround()
        {
            var earth=new List<Vector3>();var earthT=new List<int>();var earthUV=new List<Vector2>();
            var wet=new List<Vector3>();var wetT=new List<int>();var wetUV=new List<Vector2>();
            void Patch(List<Vector3> v,List<int> t,List<Vector2> uv,float x,float z,float rx,float rz,float turn)
            {
                const int sides=16;int first=v.Count;v.Add(new Vector3(x,H(x,z)+.024f,z));uv.Add(new Vector2(.5f,.5f));
                for(int j=0;j<sides;j++){
                    float a=j*Mathf.PI*2/sides,c=Mathf.Cos(a),s=Mathf.Sin(a);
                    float px=x+c*rx*Mathf.Cos(turn)-s*rz*Mathf.Sin(turn),pz=z+c*rx*Mathf.Sin(turn)+s*rz*Mathf.Cos(turn);
                    v.Add(new Vector3(px,H(px,pz)+.024f,pz));uv.Add(new Vector2(.5f+c*.5f,.5f+s*.5f));
                }
                for(int j=0;j<sides;j++)t.AddRange(new[]{first,first+1+j,first+1+(j+1)%sides});
            }
            foreach(var item in scenery){
                bool tree=item.name=="Broadleaf"||item.name=="Cherry"||item.name=="Pine"||item.name=="Bamboo";
                var p=item.transform.position;
                if(tree&&TrailDistance(p.x,p.z)>3.4f){
                    Patch(earth,earthT,earthUV,p.x,p.z,.68f,.52f,p.z);
                }
            }

            // Terrain-fitted wet soil and grouped shore plants, not a uniform decorative border.
            var reeds=new List<Vector3>();var reedT=new List<int>();
            for(int i=34;i<channel.Length-1;i+=2){
                var center=channel[i];if(H(center.x,center.y)>.4f)continue;
                var along=(channel[i+1]-channel[i-1]).normalized;var normal=new Vector2(-along.y,along.x);
                for(int side=-1;side<=1;side+=2){
                    Vector2 bank=center;bool found=false;
                    for(float r=.7f;r<5.2f;r+=.18f){bank=center+normal*side*r;if(H(bank.x,bank.y)>-.58f){found=true;break;}}
                    if(!found||TrailDistance(bank.x,bank.y)<3.1f||PlotOverlap(plots,new Vector3(bank.x,0,bank.y),.6f))continue;
                    Patch(wet,wetT,wetUV,bank.x,bank.y,1.2f+Mathf.PerlinNoise(i*.8f,side)*.7f,.65f,i*.7f);
                    if(i%6!=0)continue;
                    for(int k=0;k<3;k++){
                        var p=bank+along*((k-1)*.33f);float h=H(p.x,p.y);
                        if(k<2){
                            var rock=Solid("Shore pebble",PrimitiveType.Sphere,new Vector3(p.x,h+.08f,p.y),new Vector3(.35f+k*.13f,.20f,.28f+k*.11f),k==0?"8C9585":"A2A697",i*41);
                            rock.GetComponent<Renderer>().sharedMaterial=DistrictPaint("Basalt Portal",12);
                        }
                        for(int blade=0;blade<5;blade++){
                            var root=new Vector3(p.x,h+.015f,p.y);float a=blade*2.4f+i,high=.25f+.17f*Mathf.Sin(blade+i)*Mathf.Sin(blade+i);
                            int start=reeds.Count;reeds.Add(root-new Vector3(.045f,0,.025f));reeds.Add(root+new Vector3(Mathf.Cos(a)*.18f,high,Mathf.Sin(a)*.18f));reeds.Add(root+new Vector3(.045f,0,.025f));
                            reedT.AddRange(new[]{start,start+1,start+2});
                        }
                    }
                }
            }
            // Quiet worn approaches connect the named landmarks with their existing courts.
            foreach(var site in new[]{new Vector2(5.5f,2.0f),new Vector2(-7.8f,7.0f),new Vector2(18.0f,4.3f),new Vector2(23.0f,2.2f),new Vector2(30.5f,2.7f)})
                if(TrailDistance(site.x,site.y)>2.0f)Patch(earth,earthT,earthUV,site.x,site.y,1.6f,1.1f,.3f);
            Surface("Root and approach earth",earth,earthT,GroundWash("Worn earth","8C7A62",.42f),earthUV);
            Surface("Damp bank wash",wet,wetT,GroundWash("Damp bank","A58F6C",.55f),wetUV);
            if(reeds.Count>0){
                var uv=new List<Vector2>();for(int i=0;i<reeds.Count;i++)uv.Add(new Vector2(.5f,.5f));
                Surface("Grouped river sedges",reeds,reedT,GroundWash("Sedge pigment","617957",1),uv);
            }
        }
    }
}
