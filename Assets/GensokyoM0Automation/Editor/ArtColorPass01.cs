// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Play01;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal static class ArtColorPass01
{
    const string Root = "docs/art-color-pass-01/evidence";

    [CliCommand("gp_color_inspect", "Inspect the actual color-pass scene and rendering chain.")]
    static object Inspect()
    {
        Directory.CreateDirectory(Root);
        var world = UnityEngine.Object.FindFirstObjectByType<QuickWorld>();
        var camera = world ? world.ViewCamera : Camera.main;
        var data = new {
            scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
            play = EditorApplication.isPlaying,
            colorSpace = QualitySettings.activeColorSpace.ToString(),
            pipeline = GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.name : "",
            ambientMode = RenderSettings.ambientMode.ToString(),
            sky = RenderSettings.ambientSkyColor.ToString(),
            equator = RenderSettings.ambientEquatorColor.ToString(),
            ground = RenderSettings.ambientGroundColor.ToString(),
            camera = camera ? new { name = camera.name, postProcessing = camera.GetUniversalAdditionalCameraData().renderPostProcessing, hdr = camera.allowHDR } : null,
            lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Select(l => new { l.name, type = l.type.ToString(), l.intensity, color = ColorUtility.ToHtmlStringRGB(l.color), shadow = l.shadows.ToString(), l.shadowStrength }).ToArray(),
            volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).Select(v => new { v.name, v.weight, v.isGlobal, profile = v.sharedProfile ? v.sharedProfile.name : "", effects = v.sharedProfile ? v.sharedProfile.components.Select(c => c.name + " active=" + c.active).ToArray() : Array.Empty<string>() }).ToArray(),
            materials = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Select(m => new {
                m.name, shader = m.shader.name,
                color = m.HasProperty("_BaseColor") ? ColorUtility.ToHtmlStringRGBA(m.GetColor("_BaseColor")) : "",
                texture = Texture(m) ? Texture(m).name : "",
                strength = m.HasProperty("_TextureStrength") ? m.GetFloat("_TextureStrength") : -1,
                smoothness = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1,
                metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1
            }).ToArray(),
            textures = new[] {"StoryRoof","StoryTimber","StoryStone","StoryBrick","Canopies","SpringFestival"}.Select(n => {
                var texture = Resources.Load<Texture2D>("Paper11/" + n);
                var path = AssetDatabase.GetAssetPath(texture);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                return new { name = n, path, srgb = importer && importer.sRGBTexture, mipmaps = importer && importer.mipmapEnabled, width = texture ? texture.width : 0, height = texture ? texture.height : 0 };
            }).ToArray()
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Root + "/runtime-audit.json", json);
        return data;
    }

    static Texture Texture(Material material) => material.HasProperty("_BaseMap")
        ? material.GetTexture("_BaseMap") : material.mainTexture;

    [CliCommand("gp_color_capture", "Capture fixed before and candidate art views in the same paused frame.")]
    static object Capture()
    {
        var world = UnityEngine.Object.FindFirstObjectByType<QuickWorld>();
        if (!world) throw new InvalidOperationException("Start the stage scene first.");
        Directory.CreateDirectory(Root);
        bool paused = EditorApplication.isPaused;
        bool reducedMotion = world.ReducedMotion;
        var camera = world.ViewCamera;
        var position = camera.transform.position;
        var rotation = camera.transform.rotation;
        float size = camera.orthographicSize;
        Rect rect = camera.rect;
        var renderers = world.GetComponentsInChildren<Renderer>();
        var visibility = renderers.Select(r => r.enabled).ToArray();
        var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
        var colors = materials.Select(m => m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white).ToArray();
        var strengths = materials.Select(m => m.HasProperty("_TextureStrength") ? m.GetFloat("_TextureStrength") : -1).ToArray();
        try {
            EditorApplication.isPaused = true;
            world.ReducedMotion = true;
            foreach (var renderer in renderers) renderer.enabled = true;
            camera.rect = new Rect(0, 0, 1, 1);
            for (int pass = 0; pass < 2; pass++) {
                foreach (var material in materials) SetPass(material, pass == 1);
                string suffix = pass == 0 ? "before" : "after";
                View(camera, "board-" + suffix, new Vector3(43, 1, 29), 53);
                View(camera, "shrine-" + suffix, new Vector3(5, 1, 7), 13);
                View(camera, "village-" + suffix, new Vector3(26, 1, 6), 15);
                var mill = renderers.FirstOrDefault(r => r.name == "Mill House");
                if (mill) {
                    View(camera, "mill-close-" + suffix, mill.bounds.center, 7);
                    View(camera, "mill-context-" + suffix, mill.bounds.center + new Vector3(3, 0, 1), 15);
                }
                View(camera, "environment-" + suffix, new Vector3(33, 1, 23), 22);
                CaptureEstates(world, camera, suffix);
            }
            File.WriteAllText(Root + "/capture.json", Newtonsoft.Json.JsonConvert.SerializeObject(new {
                frame = Time.frameCount, time = Time.time, scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                width = 1600, height = 900, angle = new[] {48, -28, 0}, distance = 105,
                method = "Same paused frame; original material parameters reconstructed; temporary estate models removed after each view",
                fixtures = "New mill levels 1/2/3 and shrine comparison use actual mesh factory at existing mill focus, temporary editor-only placement"
            }, Newtonsoft.Json.Formatting.Indented));
        } finally {
            for (int i = 0; i < materials.Length; i++) {
                if (materials[i].HasProperty("_BaseColor")) materials[i].SetColor("_BaseColor", colors[i]);
                if (strengths[i] >= 0) materials[i].SetFloat("_TextureStrength", strengths[i]);
            }
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visibility[i];
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.orthographicSize = size;
            camera.rect = rect;
            world.ReducedMotion = reducedMotion;
            EditorApplication.isPaused = paused;
        }
        return new { directory = Root, frame = Time.frameCount, paired = true };
    }

    static void CaptureEstates(QuickWorld world, Camera camera, string suffix)
    {
        var paint = typeof(QuickWorld).GetMethod("DistrictPaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var mill = world.GetComponentsInChildren<Renderer>().First(r => r.name == "Mill House");
        Vector3 focus = mill.bounds.center;
        for (int level = 1; level <= 3; level++) {
            var mesh = PaperCraftModels.CreatePropertyEstate(2, level, out var slots);
            var fixture = new GameObject("Color review temporary mill");
            var hidden = mill.GetComponentsInChildren<Renderer>();
            var originalVisibility = hidden.Select(renderer => renderer.enabled).ToArray();
            try {
                fixture.transform.position = new Vector3(focus.x, mill.bounds.min.y, focus.z);
                fixture.transform.rotation = Quaternion.Euler(0, 0, 0);
                fixture.AddComponent<MeshFilter>().sharedMesh = mesh;
                fixture.AddComponent<MeshRenderer>().sharedMaterials = slots.Select(slot => (Material)paint.Invoke(world, new object[] {"Market Shop", slot})).ToArray();
                foreach (var material in fixture.GetComponent<Renderer>().sharedMaterials) SetPass(material, suffix == "after");
                foreach (var renderer in hidden) renderer.enabled = false;
                View(camera, "estate-level-" + level + "-" + suffix, fixture.transform.position + Vector3.up * 1.7f, 4);
                if (level == 3) {
                    View(camera, "estate-context-" + suffix, focus + new Vector3(2, 0, 0), 14);
                    View(camera, "estate-shrine-" + suffix, focus + new Vector3(-4, 0, 0), 12);
                }
            } finally {
                for (int i = 0; i < hidden.Length; i++) hidden[i].enabled = originalVisibility[i];
                UnityEngine.Object.DestroyImmediate(fixture);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }

    static void SetPass(Material material, bool candidate)
    {
        if (material.name == "StoryTimber" || material.name == "StoryTimberFrame") {
            bool frame = material.name == "StoryTimberFrame";
            ColorUtility.TryParseHtmlString(candidate ? (frame ? "#514338" : "#916B49") : "#743B2F", out var color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_TextureStrength", candidate ? (frame ? .22f : .32f) : .50f);
        }
        if (material.name == "StoryRoof") {
            ColorUtility.TryParseHtmlString(candidate ? "#304761" : "#284367", out var color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_TextureStrength", candidate ? .18f : .24f);
        }
    }

    static void View(Camera camera, string name, Vector3 focus, float size)
    {
        camera.transform.rotation = Quaternion.Euler(48, -28, 0);
        camera.transform.position = focus - camera.transform.forward * 105;
        camera.orthographicSize = size;
        var target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        try {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes(Root + "/" + name + ".png", image.EncodeToPNG());
        } finally {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    [CliCommand("gp_color_windows", "Build an isolated color-pass Windows candidate.")]
    static object BuildWindows() => Build(false);
    [CliCommand("gp_color_web", "Build an isolated color-pass Web candidate.")]
    static object BuildWeb() => Build(true);
    static object Build(bool web) => typeof(StageWebProduction).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
        .Invoke(null, new object[] {web, "Builds/Art-Color-Pass-01/Candidate"});
}
