// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace GP.Play01 {
public sealed partial class Play01Game {
    // All variation is local presentation data; never consume the authoritative RNG.
    private GameObject PaintedSurface(string name, Vector3[] vertices, int[] triangles, Vector2[] uv, Material material) {
        var mesh = new Mesh { name = name };
        mesh.vertices = vertices; mesh.triangles = triangles; mesh.uv = uv;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(transform);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
    private void BuildPaintedHighlands() {
        const int columns = 96, rows = 24;
        var v = new Vector3[(columns+1)*(rows+1)]; var uv = new Vector2[v.Length];
        var stone = new List<int>(); var turf = new List<int>();
        for(int z=0; z<=rows; z++) for(int x=0; x<=columns; x++) {
            float angle=x*2*Mathf.PI/columns, radius=z/(float)rows;
            float outline=1+.065f*Mathf.Sin(angle*5)+.04f*Mathf.Cos(angle*3);
            float px=-7+Mathf.Cos(angle)*23*radius*outline, pz=45+Mathf.Sin(angle)*11*radius*outline;
            float envelope=Mathf.Pow(1-radius*radius,1.5f);
            float ripple=1.1f*Mathf.Sin(px*.3f+pz*.2f)+.5f*Mathf.Sin(px*.6f-pz*.4f);
            float h=Mathf.Max(0,envelope*(12+ripple));
            float terraceDistance=Vector2.Distance(new Vector2(px,pz),new Vector2(-7,42));
            h=Mathf.Lerp(7.9f,h,Mathf.SmoothStep(0,1,(terraceDistance-2.5f)/3));
            int n=z*(columns+1)+x;v[n]=new Vector3(px,h,pz);uv[n]=new Vector2(px*.17f,pz*.17f);
        }
        for(int z=0; z<rows; z++) for(int x=0; x<columns; x++) {
            int a=z*(columns+1)+x,b=a+1,c=a+columns+1,d=c+1;
            // Radial construction gives the ridge an organic outline instead of a rectangular skirt.
            turf.AddRange(new[]{a,b,c,b,d,c});
        }
        var go=PaintedSurface("Painted continuous mountain ridge",v,turf.ToArray(),uv,Painted("GrassPainted",new Color(.63f,.76f,.56f),1));
        var mesh=go.GetComponent<MeshFilter>().sharedMesh;mesh.subMeshCount=2;
        mesh.SetTriangles(stone,0);mesh.SetTriangles(turf,1);mesh.RecalculateNormals();
        go.GetComponent<MeshRenderer>().sharedMaterials=new[]{Material(new Color(.57f,.61f,.57f)),Painted("GrassPainted",new Color(.65f,.79f,.55f),1)};
        Rock("Waterfall escarpment",new Vector3(2,0,39.5f),new Vector3(3.4f,11.2f,3),new Color(.55f,.61f,.58f),721);
        // Low irregular ledges join the foreground to the ridge without repeating towers.
        for(int i=0;i<15;i++) {
            float x=-26+i*2.65f;var p=new Vector3(x,.1f,36.5f+Mathf.Sin(i*.8f)*.65f);
            Rock("Weathered foothill",p,new Vector3(2.4f,1.2f+i%3*.35f,2),new Color(.54f,.59f,.50f),701+i);
        }
    }
    private GameObject PaperCanopy(string name,Vector3 p,Vector3 size,Color tint,int seed) {
        const int segments=32, rings=6;
        var v=new Vector3[(rings+1)*(segments+1)];var uv=new Vector2[v.Length];var t=new List<int>();
        for(int r=0;r<=rings;r++) for(int i=0;i<=segments;i++) {
            float a=i*2*Mathf.PI/segments, f=r/(float)rings;
            float lobe=1+.13f*Mathf.Sin(a*5+seed)+.055f*Mathf.Cos(a*9+seed);
            int n=r*(segments+1)+i;
            v[n]=p+new Vector3(Mathf.Cos(a)*size.x*f*lobe,size.y*(.18f+.82f*Mathf.Sqrt(1-f*f)),Mathf.Sin(a)*size.z*f*lobe);
            uv[n]=new Vector2(.5f+Mathf.Cos(a)*f*.5f,.5f+Mathf.Sin(a)*f*.5f);
            if(r<rings&&i<segments) {int b=n+segments+1;t.AddRange(new[]{n,n+1,b,n+1,b+1,b});}
        }
        return PaintedSurface(name,v,t.ToArray(),uv,Material(tint));
    }
    private void BuildPaperRegions() {
        string[] ids={"scarlet-mansion","magic-forest","bamboo-forest","myouren-temple","old-hell","netherworld"};
        Vector3[] centers={new Vector3(14,0,30),new Vector3(8,0,15),new Vector3(-24,0,17),new Vector3(-8,0,4),new Vector3(-25,0,-5),new Vector3(-17,0,-14)};
        float[] scales={1.65f,1.5f,1.5f,1.45f,1.35f,1.45f};
        for(int i=0;i<ids.Length;i++) {
            var go=Spawn(ids[i],centers[i],Vector3.one*scales[i]);go.name="Regional landmark "+ids[i];
            // Existing foliage is retained except where it intersects the imported landmark.
            var bounds=new Bounds(centers[i],Vector3.zero);
            foreach(var r in go.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
            bounds.Expand(1.2f);
            foreach(var tree in transform.Cast<Transform>().Where(t=>t.name.EndsWith("tree")||t.name=="Bamboo cluster").ToArray())
                if(bounds.Contains(tree.position+Vector3.up))tree.gameObject.SetActive(false);
        }
        // A small field and orchard make the village frontage read as a place to live.
        for(int row=0;row<4;row++) {
            var p=new Vector3(28+row*1.1f,0,-13);
            Part("Village cultivated soil",PrimitiveType.Cube,p,new Vector3(.85f,.08f,4),new Color(.47f,.35f,.23f));
            for(int j=0;j<7;j++)PaperCanopy("Vegetable rosette",p+new Vector3(0,.05f,-1.6f+j*.5f),new Vector3(.3f,.28f,.3f),new Color(.39f,.60f,.30f),row*7+j);
        }
    }
}}
