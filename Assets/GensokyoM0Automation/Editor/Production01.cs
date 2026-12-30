// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Play01;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
internal static class Production01 {
    const string Evidence="planning/evidence/P-PROD-01";
    const string Scene="Assets/GensokyoPartyMap02/Scenes/PMap02.unity";
    static bool queued;
    [CliCommand("gp_prod_check","Check imported landmarks, sculpted mesh and real gameplay frame without changing rules.")]
    static object Check(){
        var game=UnityEngine.Object.FindFirstObjectByType<Play01Game>();
        if(game==null||!game.Map02||!EditorApplication.isPlaying)throw new Exception("Run owned sample first");
        var conflicts=new System.Collections.Generic.List<string>();
        var landmarks=game.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Regional landmark ")).ToArray();
        var routes=game.GetComponentsInChildren<LineRenderer>().Where(r=>r.name.StartsWith("Route ")).ToArray();
        foreach(var landmark in landmarks)foreach(var renderer in landmark.GetComponentsInChildren<MeshRenderer>())foreach(var route in routes){
            var a=route.GetPosition(0);var b=route.GetPosition(route.positionCount-1);var bounds=renderer.bounds;
            if(bounds.min.x<Mathf.Max(a.x,b.x)+1.5f&&bounds.max.x>Mathf.Min(a.x,b.x)-1.5f&&bounds.min.z<Mathf.Max(a.z,b.z)+1.5f&&bounds.max.z>Mathf.Min(a.z,b.z)-1.5f)conflicts.Add(landmark.name+"/"+renderer.name+" vs "+route.name);
        }
        var mesh=game.transform.Find("Painted continuous mountain ridge").GetComponent<MeshFilter>().sharedMesh;
        if(mesh.vertices.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)))throw new Exception("Non-finite ridge vertex");
        var result=new{frame=Time.frameCount,landmarks=landmarks.Length,routeCorridorConflicts=conflicts.Distinct().ToArray(),ridgeVertices=mesh.vertexCount,pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name,background=Application.runInBackground};
        Directory.CreateDirectory(Evidence);File.WriteAllLines(Evidence+"/runtime-audit.txt",new[]{"frame="+Time.frameCount,"landmarks="+landmarks.Length,"ridgeVertices="+mesh.vertexCount,"conflicts="+conflicts.Distinct().Count()}.Concat(conflicts.Distinct()));return result;
    }
    [CliCommand("gp_prod_build","Queue isolated V1 internal Windows build; keep previous playable builds intact.")]
    static object Build(){
        if(queued||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)throw new Exception("Editor busy");
        if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))throw new Exception("Unsaved scene preserved");
        Directory.CreateDirectory(Evidence);queued=true;int ticks=0;
        EditorApplication.CallbackFunction callback=null;
        callback=()=>{if(++ticks<3)return;EditorApplication.update-=callback;
            try{
                string output="Builds/P-PROD-01-Windows/GensokyoParty.exe";
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(Evidence+"/build-started.txt",DateTime.UtcNow.ToString("O"));
                M05CliBuild.BeginUnusedInferenceScope();
                var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},target=BuildTarget.StandaloneWindows64,locationPathName=output,extraScriptingDefines=new[]{"GP_PLAY01_BUILD_PROOF"},options=BuildOptions.DetailedBuildReport});
                File.WriteAllText(Evidence+"/build.txt",$"result={r.summary.result}\nerrors={r.summary.totalErrors}\nwarnings={r.summary.totalWarnings}\noutput={r.summary.outputPath}\ntime={r.summary.totalTime}\nbytes={r.summary.totalSize}");
                File.WriteAllLines(Evidence+"/build-messages.txt",r.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception||m.type==LogType.Warning).Select(m=>m.type+": "+m.content));
            }catch(Exception e){File.WriteAllText(Evidence+"/build-exception.txt",e.ToString());}
            finally{M05CliBuild.EndUnusedInferenceScope(Evidence+"/stripped-compute.tsv");queued=false;}
        };EditorApplication.update+=callback;return new{queued=true};
    }
    [CliCommand("gp_prod_export","Persist the new sculpted ridge through native AssetDatabase and Prefab APIs.")]
    static object Export(){
        var game=UnityEngine.Object.FindFirstObjectByType<Play01Game>();
        if(!EditorApplication.isPlaying||game==null||!game.Map02)throw new Exception("Run owned sample first");
        string folder="Assets/GensokyoPartyMap02/Modules/PaperLandscapeV1";
        if(AssetDatabase.IsValidFolder(folder))throw new Exception("Export already exists; preserve editable resource");
        AssetDatabase.CreateFolder("Assets/GensokyoPartyMap02/Modules","PaperLandscapeV1");
        var source=game.transform.Find("Painted continuous mountain ridge");
        var copy=UnityEngine.Object.Instantiate(source.gameObject);copy.name=source.name;
        try{
            var filter=copy.GetComponent<MeshFilter>();var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            AssetDatabase.CreateAsset(mesh,folder+"/Highlands.asset");filter.sharedMesh=mesh;
            var renderer=copy.GetComponent<MeshRenderer>();var mats=renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++){mats[i]=new Material(mats[i]);AssetDatabase.CreateAsset(mats[i],folder+"/Highlands-"+i+".mat");}
            renderer.sharedMaterials=mats;PrefabUtility.SaveAsPrefabAsset(copy,folder+"/Highlands.prefab");AssetDatabase.SaveAssets();
        }finally{UnityEngine.Object.DestroyImmediate(copy);}
        return new{folder};
    }
}
