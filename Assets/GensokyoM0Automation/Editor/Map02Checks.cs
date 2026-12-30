// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using GP.Play01;
internal static class Map02Checks {
[CliCommand("gp_map02_build","Build isolated internal Windows sample.")]
static object Build(){if(EditorApplication.isPlaying||EditorApplication.isCompiling||BuildPipeline.isBuildingPlayer)throw new Exception("Busy");string output="Builds/P-MAP-02-Windows-"+DateTime.Now.ToString("HHmmss")+"/GensokyoParty.exe";Directory.CreateDirectory(Path.GetDirectoryName(output));EditorApplication.delayCall+=()=>{M05CliBuild.BeginUnusedInferenceScope();try{var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/GensokyoPartyMap02/Scenes/PMap02.unity"},target=BuildTarget.StandaloneWindows64,locationPathName=output});File.WriteAllText("planning/evidence/P-MAP-02/windows-build.txt",$"result={r.summary.result}\noutput={r.summary.outputPath}\nerrors={r.summary.totalErrors}\nwarnings={r.summary.totalWarnings}\ntime={r.summary.totalTime}");}finally{M05CliBuild.EndUnusedInferenceScope("planning/evidence/P-MAP-02/stripped-compute.tsv");}};return new{output};}
[CliCommand("gp_map02_audit","Audit real renderer bounds against 3m route corridors.")]
static object Audit(){var game=UnityEngine.Object.FindFirstObjectByType<Play01Game>();var nodes=game.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Node ")).ToDictionary(t=>t.name.Substring(5),t=>t.position);var routes=game.GetComponentsInChildren<LineRenderer>();var props=game.GetComponentsInChildren<Transform>().Where(t=>t.name.EndsWith("assembly")||t.name.EndsWith("tree")||t.name=="Bamboo cluster");var conflicts=new System.Collections.Generic.List<string>();foreach(var p in props){var renderers=p.GetComponentsInChildren<Renderer>();if(renderers.Length==0)continue;var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);foreach(var route in routes){var a=route.GetPosition(0);var z=route.GetPosition(route.positionCount-1);float minX=Mathf.Min(a.x,z.x)-1.5f,maxX=Mathf.Max(a.x,z.x)+1.5f,minZ=Mathf.Min(a.z,z.z)-1.5f,maxZ=Mathf.Max(a.z,z.z)+1.5f;if(b.min.x<maxX&&b.max.x>minX&&b.min.z<maxZ&&b.max.z>minZ)conflicts.Add(p.name+" "+p.position+" / "+route.name);}}File.WriteAllLines("planning/evidence/P-MAP-02/clearance.txt",conflicts.Count==0?new[]{"PASS renderer bounds road conflicts=0"}:conflicts.ToArray());return new{nodes=nodes.Count,conflicts=conflicts.ToArray()};}
}
