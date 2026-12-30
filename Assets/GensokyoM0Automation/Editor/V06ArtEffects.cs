// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class V06ArtEffects
{
    [CliCommand("gp_art_effects_capture", "Render the three real incident particle prefabs in a temporary preview scene.")]
    private static object Capture()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Wait for the existing Editor operation.");
        var original=SceneManager.GetActiveScene();var scratch=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(scratch);var active=RenderTexture.active;var target=new RenderTexture(1800,700,24);var texture=new Texture2D(1800,700,TextureFormat.RGB24,false);
        try
        {
            var camera=new GameObject("Effects Art Camera").AddComponent<Camera>();camera.transform.position=new Vector3(0,18,-16);camera.transform.LookAt(Vector3.zero);
            camera.orthographic=true;camera.orthographicSize=9;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.93f,.95f);camera.targetTexture=target;
            string[] ids={"scarlet-mist","spring-snow","eternal-night"};int[] counts=new int[3];
            for(int i=0;i<3;i++)
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(V06ArtProduction.Art+"/Effects/"+ids[i]+".prefab"));
                go.transform.position=new Vector3((i-1)*12,1,0);go.transform.localScale=Vector3.one*.6f;
                var particles=go.GetComponent<ParticleSystem>();particles.useAutoRandomSeed=false;particles.randomSeed=(uint)(i+1);particles.Simulate(3,true,true,true);counts[i]=particles.particleCount;
            }
            camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1800,700),0,0);texture.Apply();
            string path="planning/evidence/P-ART-01/effects-gallery.png";File.WriteAllBytes(path,texture.EncodeToPNG());return new{path,particles=counts};
        }
        finally{foreach(var root in scratch.GetRootGameObjects())foreach(var camera in root.GetComponentsInChildren<Camera>())camera.targetTexture=null;RenderTexture.active=active;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(texture);SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scratch,true);}
    }
    [CliCommand("gp_art_effects", "Prepare three bounded incident particle prefabs; this does not enable incident rules.")]
    private static object Create()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Wait for the existing Editor operation.");
        string folder=V06ArtProduction.Art+"/Effects";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
        var original=SceneManager.GetActiveScene();var scratch=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(scratch);
        try
        {
            string[] ids={"scarlet-mist","spring-snow","eternal-night"},textures={"mist","snowflake","star"};
            Color[] colors={new Color(.62f,.29f,.4f,.55f),new Color(.36f,.56f,.68f,.9f),new Color(.43f,.4f,.65f,.85f)};
            for(int i=0;i<3;i++)
            {
                string prefab=folder+"/"+ids[i]+".prefab";
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(shader==null)throw new InvalidOperationException("Missing installed URP particle shader.");
                string matPath=folder+"/"+ids[i]+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(material==null)
                {
                    material=new Material(shader);material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(V06ArtProduction.Art+"/icons/effects/"+textures[i]+".png"));
                    material.SetFloat("_Surface",1);material.SetFloat("_Blend",0);material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=(int)RenderQueue.Transparent;
                    AssetDatabase.CreateAsset(material,matPath);
                }
                var go=new GameObject(ids[i]+" (Art Preview)");var particles=go.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=particles.main;main.duration=8;main.loop=true;main.maxParticles=i==0?32:80;main.startLifetime=4;main.startSpeed=i==0?.15f:.3f;
                main.startSize=i==0?new ParticleSystem.MinMaxCurve(2,4):new ParticleSystem.MinMaxCurve(.22f,.42f);main.startColor=colors[i];main.simulationSpace=ParticleSystemSimulationSpace.Local;
                var emission=particles.emission;emission.rateOverTime=i==0?5:15;
                var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(14,1,10);
                var velocity=particles.velocityOverLifetime;velocity.enabled=true;velocity.y=i==1?-.25f:.06f;
                var fade=particles.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(1,.75f),new GradientAlphaKey(0,1)});fade.color=gradient;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
                PrefabUtility.SaveAsPrefabAsset(go,prefab);UnityEngine.Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();return new{prefabs=3,maximumParticles=new[]{32,80,80},rulesEnabled=false};
        }
        finally{SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scratch,true);}
    }
}
