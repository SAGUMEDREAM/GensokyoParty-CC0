// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class V06ArtProduction
{
    internal const string Art = "Assets/GensokyoPartyArt/V06";
    private const string Evidence = "planning/evidence/P-ART-01";
    [Serializable] private sealed class Geometry { public string id; public Vector3[] vertices; public Vector2[] uv; public int[] triangles; }

    [CliCommand("gp_art_environment", "Read current local art and build settings without changing them.")]
    private static object Environment() => new
    {
        pipeline = GraphicsSettings.currentRenderPipeline == null ? "Built-in" : GraphicsSettings.currentRenderPipeline.name,
        target = EditorUserBuildSettings.activeBuildTarget.ToString(),
        androidCodeGeneration = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android).ToString(),
        androidCompiler = PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Android).ToString(),
        standaloneBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone).ToString(),
        enterPlayModeOptions = EditorSettings.enterPlayModeOptions.ToString(),
        enterPlayModeOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled,
        compiling = EditorApplication.isCompiling, playing = EditorApplication.isPlaying,
        scene = SceneManager.GetActiveScene().path
    };

    [CliCommand("gp_art_fast_android", "Use documented Faster smaller builds IL2CPP code generation for local Android iteration.")]
    private static object FastAndroid()
    {
        Idle();
        Directory.CreateDirectory(Evidence);
        string path = Evidence + "/android-code-generation-before.txt";
        var before = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android);
        if (!File.Exists(path)) File.WriteAllText(path, before.ToString());
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
        return new { before = before.ToString(), after = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android).ToString(), scope = "local internal builds; runtime performance must be checked" };
    }

    [CliCommand("gp_art_import", "Batch import this task's art, preserving existing assets and GUIDs.")]
    private static object Import()
    {
        Idle();
        Directory.CreateDirectory(Art);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string category in new[] { "characters", "icons", "audio", "fonts" })
            {
                string source = "docs/art/v06/" + category;
                if (!Directory.Exists(source)) continue;
                foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase) || f.EndsWith("LICENSE.txt", StringComparison.OrdinalIgnoreCase)))
                {
                    // Only task-authored neutral runtime variants enter Unity.
                    if (file.Replace('\\', '/').Contains("/drafts/")) continue;
                    string destination = Art + "/" + category + file.Substring(source.Length).Replace('\\', '/');
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (!File.Exists(destination)) File.Copy(file, destination);
                    else if (!File.ReadAllBytes(destination).SequenceEqual(File.ReadAllBytes(file)))
                        throw new IOException("Asset differs; preserve and version it: " + destination);
                }
            }
            Directory.CreateDirectory(Art + "/Models");
            string palette = Art + "/Models/palette.png";
            if (!File.Exists(palette)) File.Copy("docs/art/v06/models/palette.png", palette);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (string file in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories))
        {
            string path = file.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = path.Contains("/Models/") ? TextureImporterType.Default : TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 512;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = path.Contains("-chibi") ? new Vector2(.5f, 0) : new Vector2(.5f,.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = path.Contains("-portrait") || path.Contains("/banners/") ? 1024 : 512;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = path.Contains("/Models/") ? FilterMode.Point : FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Models/palette.png");
        string matPath = Art + "/Models/Scenery.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "Neutral Scenery Palette";
            material.SetTexture("_BaseMap", paletteTexture);
            material.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(material, matPath);
        }
        int count=0, triangles=0;
        Scene originalScene = SceneManager.GetActiveScene();
        Scene scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scratch);
        try
        {
        foreach (string file in Directory.GetFiles("docs/art/v06/models", "*.meshdata.json"))
        {
            Geometry data = JsonUtility.FromJson<Geometry>(File.ReadAllText(file));
            if (data.vertices.Length != data.uv.Length || data.triangles.Any(i => i < 0 || i >= data.vertices.Length))
                throw new InvalidDataException(file);
            string meshPath = Art + "/Models/" + data.id + ".asset";
            string prefabPath = Art + "/Models/" + data.id + ".prefab";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = data.id, vertices = data.vertices, uv = data.uv, triangles = data.triangles };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                var go = new GameObject(data.id);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=material;
                PrefabUtility.SaveAsPrefabAsset(go,prefabPath);
                UnityEngine.Object.DestroyImmediate(go);
            }
            count++; triangles += mesh.triangles.Length/3;
        }
        }
        finally
        {
            SceneManager.SetActiveScene(originalScene);
            EditorSceneManager.CloseScene(scratch, true);
        }
        AssetDatabase.SaveAssets();
        return new { models=count, triangles, textures=Directory.GetFiles(Art,"*.png",SearchOption.AllDirectories).Length };
    }

    [CliCommand("gp_art_gallery", "Create a separate neutral-lit model gallery without modifying existing scenes.")]
    private static object Gallery()
    {
        Idle();
        if (Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))
            throw new InvalidOperationException("Preserve unsaved scenes before opening a gallery.");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Art Gallery Camera").AddComponent<Camera>();
        camera.transform.position=new Vector3(0,23,-27);camera.transform.rotation=Quaternion.Euler(43,0,0);
        camera.orthographic=true;camera.orthographicSize=14.3f;camera.backgroundColor=new Color(.91f,.93f,.95f);
        camera.clearFlags=CameraClearFlags.SolidColor;
        var light=new GameObject("D65 Daylight").AddComponent<Light>();light.type=LightType.Directional;
        light.useColorTemperature=true;light.colorTemperature=6500;light.color=Color.white;light.intensity=1.6f;
        light.transform.rotation=Quaternion.Euler(50,-25,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.67f,.7f);
        RenderSettings.skybox=null;
        string[] ids={"hakurei-shrine","human-village","magic-forest","scarlet-mansion","youkai-mountain","bamboo-forest","old-hell","netherworld","myouren-temple"};
        for(int i=0;i<ids.Length;i++)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+ids[i]+".prefab");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position=new Vector3((i%3-1)*6,0,(1-i/3)*5.7f);
        }
        Directory.CreateDirectory("Assets/GensokyoPartyArt/Scenes");
        const string path="Assets/GensokyoPartyArt/Scenes/V06ArtGallery.unity";
        if (File.Exists(path)) throw new IOException("Preserve the existing gallery.");
        EditorSceneManager.SaveScene(scene,path);
        return new {scene=path,models=ids.Length,kelvin=6500};
    }

    [CliCommand("gp_art_capture", "Render the actual gallery camera to a saved PNG for model inspection.")]
    private static object Capture() => RenderGallery("models-gallery");
    private static object RenderGallery(string filename)
    {
        var camera=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Single(c=>c.name=="Art Gallery Camera");
        var previous=camera.targetTexture;var active=RenderTexture.active;
        var target=new RenderTexture(1920,1200,24);
        var texture=new Texture2D(1920,1200,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            texture.ReadPixels(new Rect(0,0,1920,1200),0,0);texture.Apply();
            Directory.CreateDirectory(Evidence);File.WriteAllBytes(Evidence+"/"+filename+".png",texture.EncodeToPNG());
        }
        finally {camera.targetTexture=previous;RenderTexture.active=active;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(texture);}
        return new {path=Path.GetFullPath(Evidence+"/"+filename+".png")};
    }

    [CliCommand("gp_art_frame_models", "Frame the owned gallery for a closer three-quarter model inspection.")]
    private static object FrameModels()
    {
        Idle();
        if(SceneManager.GetActiveScene().path!="Assets/GensokyoPartyArt/Scenes/V06ArtGallery.unity")
        {
            if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))
                throw new InvalidOperationException("Preserve unsaved scenes first.");
            EditorSceneManager.OpenScene("Assets/GensokyoPartyArt/Scenes/V06ArtGallery.unity");
        }
        var camera=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Single(c=>c.name=="Art Gallery Camera");
        camera.transform.position=new Vector3(-15,24,-28);camera.transform.LookAt(new Vector3(0,.7f,0));
        camera.orthographicSize=9.3f;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        return Capture();
    }

    [CliCommand("gp_art_characters", "Create and render a native sprite gallery on a neutral background.")]
    private static object Characters()
    {
        Idle();
        if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))
            throw new InvalidOperationException("Preserve unsaved scenes first.");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Art Gallery Camera").AddComponent<Camera>();
        camera.transform.position=new Vector3(0,0,-20);camera.orthographic=true;camera.orthographicSize=6;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.96f,.965f,.973f);
        string[] ids={"reimu","marisa","sakuya","cirno","sanae","youmu","nitori","yukari"};
        for(int i=0;i<ids.Length;i++)
        {
            foreach(string kind in new[]{"chibi","portrait"})
            {
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"/characters/"+ids[i]+"-"+kind+"-neutral-v2.png");
                if(sprite==null)throw new FileNotFoundException(ids[i]+" "+kind);
                var go=new GameObject(ids[i]+"-"+kind);go.AddComponent<SpriteRenderer>().sprite=sprite;
                float height=kind=="chibi"?2.7f:4.8f;
                go.transform.localScale=Vector3.one*(height/sprite.bounds.size.y);
                go.transform.position=new Vector3(-8.1f+i*2.32f,kind=="chibi"?-5f:2.3f,0);
            }
        }
        const string path="Assets/GensokyoPartyArt/Scenes/V06CharacterGallery.unity";
        if(File.Exists(path))throw new IOException("Preserve the existing character gallery.");
        EditorSceneManager.SaveScene(scene,path);
        RenderGallery("characters-gallery");
        return new{scene=path,characters=8,sprites=16,evidence=Evidence+"/characters-gallery.png"};
    }

    private static void Idle()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Wait for the existing Editor to be idle.");
    }
}

// Project-local generated Gradle properties only; retains system default SOCKS and TLS.
internal sealed class V06GradleBuildCache : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string generated=Path.GetFullPath(Path.Combine(path,"..","gradle.properties"));
        string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."))+Path.DirectorySeparatorChar;
        if(!generated.StartsWith(project,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Expected project-local Gradle output.");
        string text=File.ReadAllText(generated);
        if(!text.Split('\n').Any(line=>line.TrimStart().StartsWith("org.gradle.caching=")))
            File.AppendAllText(generated,"\n# GensokyoParty local iteration; generated file only\norg.gradle.caching=true\n");
    }
}
