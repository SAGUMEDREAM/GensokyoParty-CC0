// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private ParticleSystem tourSnow;
        private GameObject tourMoonlight;
        private string visibleTourWeather;

        private void TourWeatherArt(string weather)
        {
            if (visibleTourWeather==weather) return;
            visibleTourWeather=weather;
            bool snow=weather=="春雪", moon=weather=="永夜";
            if(snow && !tourSnow)
            {
                var snowCloud=Root("春雪 · 飘落的春瓣");
                tourSnow=snowCloud.AddComponent<ParticleSystem>();
                tourSnow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=tourSnow.main;
                main.loop=true;main.playOnAwake=false;main.maxParticles=700;main.startLifetime=5.25f;
                main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(.17f,.36f);
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startRotation3D=true;main.startRotationZ=new ParticleSystem.MinMaxCurve(0,Mathf.PI);
                var shape=tourSnow.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Box;
                shape.scale=new Vector3(42,3,35);
                var emission=tourSnow.emission;emission.rateOverTime=88;
                var wind=tourSnow.velocityOverLifetime;wind.enabled=true;wind.space=ParticleSystemSimulationSpace.World;
                wind.x=new ParticleSystem.MinMaxCurve(.27f,.85f);wind.y=new ParticleSystem.MinMaxCurve(-3,-2);
                wind.z=new ParticleSystem.MinMaxCurve(-.25f,.18f);
                var rotation=tourSnow.rotationOverLifetime;rotation.enabled=true;
                rotation.z=new ParticleSystem.MinMaxCurve(-1.8f,1.8f);
                var flakes=new Mesh{name="春雪纸瓣"};
                flakes.vertices=new[]{new Vector3(-.50f,0,0),new Vector3(.09f,.42f,-.19f),new Vector3(.58f,.12f,0),new Vector3(-.12f,-.31f,.11f)};
                flakes.triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0};flakes.RecalculateNormals();flakes.RecalculateBounds();
                meshes.Add(flakes);
                var painter=tourSnow.GetComponent<ParticleSystemRenderer>();
                painter.renderMode=ParticleSystemRenderMode.Mesh;painter.mesh=flakes;
                painter.sharedMaterial=Ink("FFF0F4");painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(tourSnow)
            {
                if(snow){tourSnow.transform.position=foot[active]+Vector3.up*10;tourSnow.Play();}
                else tourSnow.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if(moon && !tourMoonlight)
            {
                tourMoonlight=Root("永夜 · 月轮与引路灯");
                void Move(GameObject go)=>go.transform.SetParent(tourMoonlight.transform,true);
                Move(Solid("月轮",PrimitiveType.Sphere,new Vector3(-6,19,64),new Vector3(7.2f,7.2f,7.2f),"FBE7B0"));
                // Place lamps beside the survey pads, pointing travellers toward the active investigation.
                foreach(int i in new[]{3,17,21,25,33,35,39,45,77,80})
                {
                    if(i>=nodes.Length) continue;
                    var p=nodes[i]+new Vector3(2.2f,0,2.2f);
                    Move(Box("灯竿",p.x,1.25f,p.z,.15f,2.55f,.15f,"685038"));
                    Move(Box("灯架",p.x+.25f,2.56f,p.z,.8f,.11f,.15f,"AC7950"));
                    Move(Solid("月灯",PrimitiveType.Sphere,p+new Vector3(.51f,2.08f,0),new Vector3(.64f,.82f,.64f),"FFCE7C"));
                    Move(Box("灯底",p.x+.51f,1.68f,p.z,.40f,.09f,.40f,"A35739"));
                }
            }
            if(tourMoonlight) tourMoonlight.SetActive(moon);
        }

        private void PositionTourSnow()
        {
            if(tourSnow && tourSnow.isPlaying)
                tourSnow.transform.position=(overview?foot[active]:aim)+Vector3.up*10;
        }
    }
}
