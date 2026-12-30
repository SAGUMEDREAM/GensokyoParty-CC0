// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Play01;
using GP.Session;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class StageWebProduction
{
    const string WebScene="Assets/GensokyoPartyWeb/Scenes/StageWeb.unity";
    static bool building;
    static string BuildRoot=>File.Exists("output/stage-web-v1/candidate.txt")
        ?File.ReadAllText("output/stage-web-v1/candidate.txt").Trim()
        :File.ReadAllText("output/stage-web-v1/build-root.txt").Trim();
    static void Idle(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||BuildPipeline.isBuildingPlayer||building)throw new InvalidOperationException("Editor busy");if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))throw new InvalidOperationException("Unsaved scenes preserved");}
    [CliCommand("gp_web_prepare","Create only the independent Unity Web presentation scene and immutable output path.")]
    static object Prepare()
    {
        Idle();Directory.CreateDirectory("output/stage-web-v1");
        if(!File.Exists("output/stage-web-v1/build-root.txt"))File.WriteAllText("output/stage-web-v1/build-root.txt","Builds/StageWeb-"+DateTime.Now.ToString("MMdd-HHmmss"));
        if(!File.Exists(WebScene)){
            Directory.CreateDirectory(Path.GetDirectoryName(WebScene));var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try {
                SceneManager.SetActiveScene(scene);var client=new GameObject("StageWebClient").AddComponent<StageWebClient>();
                client.Art=AssetDatabase.LoadAssetAtPath<Play01Art>("Assets/GensokyoPartyPlay01/Art/Play01Art.asset");
                if(!client.Art)throw new InvalidOperationException("Existing art catalog missing");
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor=new Color(.78f,.88f,.86f);RenderSettings.ambientEquatorColor=new Color(.69f,.76f,.69f);RenderSettings.ambientGroundColor=new Color(.53f,.58f,.51f);
                RenderSettings.fog=false;EditorSceneManager.SaveScene(scene,WebScene);
            }finally {EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(previous);}
        }
        const string art="Assets/GensokyoPartyArt/V06/characters/reimu-portrait-neutral-v2.png";
        const string template="Assets/WebGLTemplates/StagePortrait/TemplateData";Directory.CreateDirectory(template);
        if(!File.Exists(template+"/portrait.png"))File.Copy(art,template+"/portrait.png");
        AssetDatabase.Refresh();return new{scene=WebScene,root=BuildRoot,resources=StageWebContract.Resources};
    }
    [CliCommand("gp_web_authority_build","Build an isolated Windows authority preserving the normal playable package.")]
    static object Windows()=>Build(false);
    [CliCommand("gp_web_client_build","Build the real Unity Web client using the existing locked toolchain.")]
    static object Web()=>Build(true);
    [CliCommand("gp_web_target","Switch to the already installed WebGL build target.")]
    static object Switch(){Idle();return new{queued=EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.WebGL,BuildTarget.WebGL)};}
    [CliCommand("gp_web_restore_target","Restore the Windows build target after Web validation.")]
    static object Restore(){Idle();return new{queued=EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64)};}
    [CliCommand("gp_art_windows","Build the art review Player without changing the active candidate.")]
    static object ArtWindows()=>Build(false,"Builds/Art-Overhaul-01-R3");
    [CliCommand("gp_art_web","Build the art review controller alongside its Player.")]
    static object ArtWeb()=>Build(true,"Builds/Art-Overhaul-01-R3");
    [CliCommand("gp_art_r4_windows","Build the isolated R4 property architecture Windows candidate.")]
    static object ArtR4Windows()=>Build(false,"Builds/Art-Overhaul-01-R4/Delivery");
    [CliCommand("gp_art_r4_web","Build the isolated R4 property architecture Unity WebGL candidate.")]
    static object ArtR4Web()=>Build(true,"Builds/Art-Overhaul-01-R4/Delivery");
    [CliCommand("gp_art_r4_finish_windows","Build the isolated R4 placement-finish Windows candidate, preserving R4.")]
    static object ArtR4FinishWindows()=>Build(false,"Builds/Art-Overhaul-01-R4-Finish-20261214h");
    [CliCommand("gp_art_r4_finish_web","Build the isolated R4 placement-finish WebGL candidate, preserving R4.")]
    static object ArtR4FinishWeb()=>Build(true,"Builds/Art-Overhaul-01-R4-Finish-20261214h");

    [CliCommand("gp_art_prepare","Author the stage seat plate and PMap02 ambient light.")]
    static object ArtPrepare()
    {
        Idle();
        const string path="Assets/GensokyoPartyMap02/Art/VisualV11/Resources/Paper11/SeatPlate.prefab";
        if(File.Exists(path))throw new IOException("Existing plate preserved");
        var previous=SceneManager.GetActiveScene();
        var scene=EditorSceneManager.OpenScene("Assets/GensokyoPartyMap02/Scenes/PMap02.unity",OpenSceneMode.Additive);
        try {
            SceneManager.SetActiveScene(scene);
            var plate=new GameObject("SeatPlate",typeof(RectTransform),typeof(UnityEngine.UI.Image));
            var rect=(RectTransform)plate.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.sizeDelta=new Vector2(260,108);
            var image=plate.GetComponent<UnityEngine.UI.Image>();
            image.color=new Color32(42,54,80,255);image.raycastTarget=false;
            if(!PrefabUtility.SaveAsPrefabAsset(plate,path))throw new IOException(path);
            UnityEngine.Object.DestroyImmediate(plate);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.78f,.84f,.91f);
            RenderSettings.ambientEquatorColor=new Color(.64f,.63f,.61f);
            RenderSettings.ambientGroundColor=new Color(.41f,.35f,.33f);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            return new{path,pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name};
        }finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
    }
    static object Build(bool web,string destination=null)
    {
        Idle();string root=destination??BuildRoot,output=web?root+"/Web":root+"/Windows/GensokyoParty.exe";
        if(web&&EditorUserBuildSettings.activeBuildTarget!=BuildTarget.WebGL)throw new InvalidOperationException("Switch with gp_web_target first and await recompile");
        if(web?File.Exists(output+"/index.html"):File.Exists(output))throw new IOException("Existing build preserved: "+output);
        string Evidence=root+"/Reports";
        Directory.CreateDirectory(Evidence);
        Directory.CreateDirectory(web?output:Path.GetDirectoryName(output));building=true;
        int ticks=0;EditorApplication.CallbackFunction callback=null;
        callback=()=>{
            if(++ticks<3)return;EditorApplication.update-=callback;
            File.WriteAllText(Evidence+"/build-"+(web?"web":"windows")+"-started.txt",DateTime.UtcNow.ToString("O"));
            var compression=PlayerSettings.WebGL.compressionFormat;bool fallback=PlayerSettings.WebGL.decompressionFallback;
            string template=PlayerSettings.WebGL.template;var stripping=PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL);
            var insecure=PlayerSettings.insecureHttpOption;
            try {
                M05CliBuild.BeginUnusedInferenceScope();
                if(web){PlayerSettings.insecureHttpOption=InsecureHttpOption.AlwaysAllowed;PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Gzip;PlayerSettings.WebGL.decompressionFallback=false;PlayerSettings.WebGL.template="PROJECT:StagePortrait";PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL,ManagedStrippingLevel.Low);}
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{web?WebScene:"Assets/GensokyoPartyMap02/Scenes/PMap02.unity"},
                    target=web?BuildTarget.WebGL:BuildTarget.StandaloneWindows64,locationPathName=output,options=BuildOptions.DetailedBuildReport,
                    extraScriptingDefines=web?new[]{"GP_STAGE_WEB","GP_STAGE_WEB_PROOF"}:new[]{"GP_QUICK36","GP_STAGE","GP_PLAY01_BUILD_PROOF"}});
                string kind=web?"web":"windows";
                File.WriteAllText(Evidence+"/build-"+kind+".txt",$"result={report.summary.result}\nerrors={report.summary.totalErrors}\nwarnings={report.summary.totalWarnings}\ntime={report.summary.totalTime}\nbytes={report.summary.totalSize}\noutput={report.summary.outputPath}\nresources={StageWebContract.Resources}\n");
                File.WriteAllLines(Evidence+"/build-"+kind+"-messages.txt",report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception||m.type==LogType.Warning).Select(m=>m.type+": "+m.content));
                if(report.summary.result==BuildResult.Succeeded&&!web)CopyTree("output/stage-gateway",root+"/Windows/StageGateway");
                if(report.summary.result==BuildResult.Succeeded&&web){
                    File.Copy("Assets/GensokyoPartyMap02/Art/VisualV11/Resources/Paper11/SpringFestival.png",output+"/TemplateData/spring.png",true);
                    File.WriteAllText(output+"/version.json",JsonUtility.ToJson(new WebVersion()));
                    CopyTree(output,root+"/Windows/StageGateway/web");
                }
            }catch(Exception e){File.WriteAllText(Evidence+"/build-"+(web?"web":"windows")+"-exception.txt",e.ToString());Debug.LogException(e);}
            finally {
                if(web){PlayerSettings.insecureHttpOption=insecure;PlayerSettings.WebGL.compressionFormat=compression;PlayerSettings.WebGL.decompressionFallback=fallback;PlayerSettings.WebGL.template=template;PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL,stripping);}
                M05CliBuild.EndUnusedInferenceScope(Evidence+"/stripped-"+(web?"web":"windows")+".tsv");building=false;
            }
        };
        EditorApplication.update+=callback;
        return new{queued=true,output};
    }
    static void CopyTree(string source,string dest){foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories)){string target=Path.Combine(dest,file.Substring(source.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target,true);}}
    [Serializable] sealed class WebVersion{public string protocol=StageWebContract.Protocol,resources=StageWebContract.Resources,rules=QuickMatch.StageRuleset;}
}
