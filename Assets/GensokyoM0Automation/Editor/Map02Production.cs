// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Play01;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
internal static class Map02Production {
const string Scene="Assets/GensokyoPartyMap02/Scenes/PMap02.unity";
const string Evidence="planning/evidence/P-MAP-02";
[CliCommand("gp_map02_create","Create isolated art sample, preserving original play scene and authoritative content.")]
static object Create(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new Exception("Editor busy");Directory.CreateDirectory("Assets/GensokyoPartyMap02/Scenes");AssetDatabase.Refresh();if(File.Exists(Scene))throw new Exception("Scene exists");var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(s);var game=new GameObject("P-MAP-02 Local Game").AddComponent<Play01Game>();game.Map02=true;game.SetContent(AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/board-v1.json"),AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/economy-v06.json"),AssetDatabase.LoadAssetAtPath<Play01Art>("Assets/GensokyoPartyPlay01/Art/Play01Art.asset"));EditorSceneManager.SaveScene(s,Scene);return new{scene=Scene};}
[CliCommand("gp_map02_begin","Start actual art sample.")]
static object Begin(){if(SceneManager.GetActiveScene().path!=Scene)throw new Exception("Wrong scene");Directory.CreateDirectory("Assets/GensokyoPartyMap02/Recovery");for(int i=0;i<SceneManager.sceneCount;i++){var old=SceneManager.GetSceneAt(i);if(old.isDirty)EditorSceneManager.SaveScene(old,"Assets/GensokyoPartyMap02/Recovery/"+old.name+"-"+DateTime.Now.ToString("HHmmss")+".unity",true);}SessionState.SetBool("GP.Play01.EditorTick",true);EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);var type=Type.GetType("UnityEditor.GameView,UnityEditor");if(type!=null){var v=EditorWindow.GetWindow(type);v.maximized=true;v.Focus();}EditorApplication.isPlaying=true;return new{requested=true};}
[CliCommand("gp_map02_overview","Set panorama presentation.")]
static object Overview(){UnityEngine.Object.FindFirstObjectByType<Play01Game>().SetMap02Overview(true);return new{requested=true};}
[CliCommand("gp_map02_follow","Set follow presentation.")]
static object Follow(){UnityEngine.Object.FindFirstObjectByType<Play01Game>().SetMap02Overview(false);return new{requested=true};}
[CliCommand("gp_map02_capture","Capture real Game View.")]
internal static object Capture(){
 var type=Type.GetType("UnityEditor.GameView,UnityEditor");EditorWindow view=type==null?null:EditorWindow.GetWindow(type);
 var prop=type?.GetProperty("drawGizmos",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
 object previous=prop?.GetValue(view);
 try{if(prop!=null)prop.SetValue(view,false);var g=UnityEngine.Object.FindFirstObjectByType<Play01Game>();string rel=Evidence+"/runtime-"+(g.Match==null?"menu":g.Match.Phase.ToString())+"-"+DateTime.Now.ToString("HHmmss")+".png";var result=ProjectGameViewCapture.CaptureGameView(1920,1080,savePath:rel,source:"screen");if(File.Exists("Assets/"+rel)){Directory.CreateDirectory(Evidence);File.Copy("Assets/"+rel,rel,true);AssetDatabase.DeleteAsset("Assets/"+rel);}return new{result,path=Path.GetFullPath(rel)};}
 finally{if(prop!=null)prop.SetValue(view,previous);}
}
[CliCommand("gp_map02_export","Save generated meshes and editable prefab library through AssetDatabase.")]
static object Export(){
 var g=UnityEngine.Object.FindFirstObjectByType<Play01Game>();if(!EditorApplication.isPlaying||g==null||!g.Map02)throw new Exception("Sample must run");
 string dir="Assets/GensokyoPartyMap02/Modules/Variants";Directory.CreateDirectory(dir);AssetDatabase.Refresh();int n=0;
 foreach(var root in g.transform.Cast<Transform>().Where(t=>t.GetComponentsInChildren<MeshFilter>().Length>0)){
 var copy=UnityEngine.Object.Instantiate(root.gameObject);copy.transform.position=Vector3.zero;string id=(n++).ToString("D3")+"_"+string.Concat(root.name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));int part=0;
 foreach(var f in copy.GetComponentsInChildren<MeshFilter>()){string stem=dir+"/"+id+"_"+(part++);var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);var old=AssetDatabase.LoadAssetAtPath<Mesh>(stem+".asset");if(old==null)AssetDatabase.CreateAsset(mesh,stem+".asset");else {EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);}f.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(stem+".asset");var r=f.GetComponent<MeshRenderer>();var mat=new Material(r.sharedMaterial);var om=AssetDatabase.LoadAssetAtPath<Material>(stem+".mat");if(om==null)AssetDatabase.CreateAsset(mat,stem+".mat");else{EditorUtility.CopySerialized(mat,om);UnityEngine.Object.DestroyImmediate(mat);}r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(stem+".mat");}
 PrefabUtility.SaveAsPrefabAsset(copy,dir+"/"+id+".prefab");UnityEngine.Object.DestroyImmediate(copy);
 }AssetDatabase.SaveAssets();return new{modules=n,directory=dir};}
[CliCommand("gp_map02_build_legacy","Build only the legacy sample scene for internal Windows review.")]
static object Build(){return BuildNow();}
static object BuildNow(){if(EditorApplication.isPlaying||EditorApplication.isCompiling)throw new Exception("Editor busy");if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))throw new Exception("Unsaved scenes preserved: cancel any pending build dialog and save or close the scene manually before building.");string output="Builds/P-MAP-02-Windows/GensokyoParty.exe";Directory.CreateDirectory(Path.GetDirectoryName(output));M05CliBuild.BeginUnusedInferenceScope();try{var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},target=BuildTarget.StandaloneWindows64,locationPathName=output,extraScriptingDefines=new[]{"GP_PLAY01_BUILD_PROOF"},options=BuildOptions.DetailedBuildReport});File.WriteAllText(Evidence+"/build.txt",r.summary.result+"\nerrors="+r.summary.totalErrors+"\nwarnings="+r.summary.totalWarnings+"\noutput="+r.summary.outputPath);return new{result=r.summary.result.ToString()};}finally{M05CliBuild.EndUnusedInferenceScope(Evidence+"/stripped-compute.tsv");}}
[CliCommand("gp_map02_clearance","Audit actual building renderer bounds against every road corridor.")]
static object Clearance(){var g=UnityEngine.Object.FindFirstObjectByType<Play01Game>();var routes=g.GetComponentsInChildren<LineRenderer>();var hits=new System.Collections.Generic.List<string>();int checkedCount=0;foreach(var t in g.GetComponentsInChildren<Transform>().Where(t=>t.name.EndsWith("assembly"))){foreach(var r in t.GetComponentsInChildren<MeshRenderer>()){checkedCount++;var b=r.bounds;foreach(var route in routes){var a=route.GetPosition(0);var z=route.GetPosition(route.positionCount-1);float minX=Mathf.Min(a.x,z.x)-1.5f,maxX=Mathf.Max(a.x,z.x)+1.5f,minZ=Mathf.Min(a.z,z.z)-1.5f,maxZ=Mathf.Max(a.z,z.z)+1.5f;if(b.min.x<maxX&&b.max.x>minX&&b.min.z<maxZ&&b.max.z>minZ)hits.Add(t.name+"/"+r.name+" vs "+route.name);}}}File.WriteAllLines(Evidence+"/clearance.txt",new[]{"checkedRenderers="+checkedCount,"conflicts="+hits.Count}.Concat(hits));return new{checkedRenderers=checkedCount,conflicts=hits.ToArray()};}
[CliCommand("gp_map02_purchase_capture","Capture only a real human purchase phase; never modify game state.")]
static object PurchaseCapture(){var g=UnityEngine.Object.FindFirstObjectByType<Play01Game>();if(g.Match==null||g.Match.ActiveSeat!=g.Match.HumanSeat||g.Match.Phase!=GP.Session.MatchPhase.Purchase||g.IsAnimating)return new{ready=false};EditorApplication.isPaused=true;return Capture();}
[CliCommand("gp_map02_build_messages","Inspect the last native build messages.")] static object BuildMessages(){var r=UnityEditor.Build.Reporting.BuildReport.GetLatestReport();var msgs=r.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception).Select(m=>m.content).ToArray();File.WriteAllLines(Evidence+"/build-errors.txt",msgs);return new{errors=msgs};}
[CliCommand("gp_map02_stop","Stop owned sample verification without changing scenes.")] static object Stop(){if(SceneManager.GetActiveScene().path!=Scene)throw new Exception("Different scene preserved");SessionState.SetBool("GP.Play01.EditorTick",false);EditorApplication.isPaused=false;EditorApplication.isPlaying=false;return new{requested=true};}
}

