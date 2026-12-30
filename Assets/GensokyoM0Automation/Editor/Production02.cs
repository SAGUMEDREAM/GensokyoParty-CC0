// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using GP.Session;
using GP.Domain;
using UnityEngine.UI;
internal static class Production02 {
    const string Root="Assets/GensokyoPartyMap02/Art/Production02";
    static bool building;
    [CliCommand("gp_prod02_build","Queue current painted world and Youmu skill in an isolated internal Windows build.")]
    static object Build(){
        if(building||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||BuildPipeline.isBuildingPlayer)throw new Exception("Editor busy");
        if(Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Select(UnityEngine.SceneManagement.SceneManager.GetSceneAt).Any(s=>s.isDirty))throw new Exception("Unsaved scene preserved");
        string evidence="planning/evidence/P-PROD-02";Directory.CreateDirectory(evidence);building=true;int ticks=0;EditorApplication.CallbackFunction callback=null;
        callback=()=>{if(++ticks<3)return;EditorApplication.update-=callback;
            try{string output="Builds/P-PROD-02-Windows/GensokyoParty.exe";Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(evidence+"/build-started.txt",DateTime.UtcNow.ToString("O"));M05CliBuild.BeginUnusedInferenceScope();
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/GensokyoPartyMap02/Scenes/PMap02.unity"},target=BuildTarget.StandaloneWindows64,locationPathName=output,extraScriptingDefines=new[]{"GP_PLAY01_BUILD_PROOF"},options=BuildOptions.DetailedBuildReport});
                File.WriteAllText(evidence+"/build.txt",$"result={report.summary.result}\nerrors={report.summary.totalErrors}\nwarnings={report.summary.totalWarnings}\ntime={report.summary.totalTime}\nbytes={report.summary.totalSize}\noutput={report.summary.outputPath}");
                File.WriteAllLines(evidence+"/build-messages.txt",report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Error||m.type==LogType.Exception||m.type==LogType.Warning).Select(m=>m.type+": "+m.content));
            }catch(Exception e){File.WriteAllText(evidence+"/build-exception.txt",e.ToString());}
            finally{M05CliBuild.EndUnusedInferenceScope(evidence+"/stripped-compute.tsv");building=false;}
        };EditorApplication.update+=callback;return new{queued=true};
    }
    [CliCommand("gp_prod02_import","Import generated production surfaces and foliage with native pixel slicing, preserving sources.")]
    static object Import(){
        Directory.CreateDirectory(Root+"/Resources/Paper02");
        string[] names={"Meadow","Cliff","Cedar","Washi","Broadleaf","Sakura","Bamboo","Hydrangea"};
        for(int sheet=0;sheet<2;sheet++){
            var src=new Texture2D(2,2,TextureFormat.RGBA32,false);src.LoadImage(File.ReadAllBytes(Root+"/Sources/"+(sheet==0?"Surfaces":"Foliage")+".png"));
            int w=src.width/2,h=src.height/2;
            for(int i=0;i<4;i++){
                string path=Root+"/Resources/Paper02/"+names[sheet*4+i]+".png";
                if(File.Exists(path))throw new Exception("Preserve existing texture: "+path);
                var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.SetPixels(src.GetPixels(i%2*w,(1-i/2)*h,w,h));tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);
            }
            UnityEngine.Object.DestroyImmediate(src);
        }
        AssetDatabase.Refresh();
        foreach(string name in names){var path=Root+"/Resources/Paper02/"+name+".png";var imp=(TextureImporter)AssetImporter.GetAtPath(path);imp.alphaIsTransparency=true;imp.mipmapEnabled=true;imp.maxTextureSize=1024;imp.wrapMode=Array.IndexOf(names,name)<4?TextureWrapMode.Repeat:TextureWrapMode.Clamp;imp.SaveAndReimport();}
        return new{textures=names};
    }
    [Serializable] sealed class EconomyData {public PropertyData[] properties;}
    [Serializable] sealed class PropertyData {public string node,region,name;public int price,rent;}
    static EditorApplication.CallbackFunction drive;
    [CliCommand("gp_prod02_skill_run","Drive actual UI to a genuine human defense window and pause for visual inspection.")]
    static object SkillRun(){
        var game=UnityEngine.Object.FindFirstObjectByType<GP.Play01.Play01Game>();
        if(!EditorApplication.isPlaying||game==null||!game.Map02)throw new Exception("Run owned scene first");
        if(drive!=null)throw new Exception("Verification already running");
        var board=GP.Graybox.BoardJson.Read(AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/board-v1.json"));
        var data=JsonUtility.FromJson<EconomyData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/economy-v06.json").text);
        var definitions=data.properties.Select(p=>new PropertyDefinition(p.node,p.region,p.name,p.price,p.rent)).ToArray();int seed=-1;
        for(int candidate=0;candidate<128&&seed<0;candidate++){
            var match=new LocalMatch(board,definitions,Enumerable.Range(0,32).Select(i=>(byte)(i+candidate)).ToArray(),0,"youmu");long now=0;
            while(match.Phase!=MatchPhase.Result){if(match.Phase==MatchPhase.RentDefense&&match.ActiveSeat==match.HumanSeat){seed=candidate;break;}var choice=match.ChooseAiAction();if(!match.Act(match.ActiveSeat,match.Revision,choice.Action,choice.EdgeId,++now).Accepted)throw new Exception("Probe action rejected");}
        }
        if(seed<0)throw new Exception("No natural defense seed");
        game.GetComponentsInChildren<Button>(true).Single(b=>b.name=="Choose youmu").onClick.Invoke();
        game.StartMatch(Enumerable.Range(0,32).Select(i=>(byte)(i+seed)).ToArray());game.SetMap02Overview(false);
        game.GetComponentsInChildren<Button>(true).Single(b=>b.name=="Speed").onClick.Invoke();
        double start=EditorApplication.timeSinceStartup;
        drive=()=>{
            if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup-start>110){EditorApplication.update-=drive;drive=null;return;}
            var match=game.Match;if(game.IsAnimating||match.ActiveSeat!=match.HumanSeat)return;
            if(match.Phase==MatchPhase.RentDefense){EditorApplication.update-=drive;drive=null;EditorApplication.isPaused=true;Directory.CreateDirectory("planning/evidence/P-PROD-02");File.WriteAllText("planning/evidence/P-PROD-02/skill-window.txt",match.StateKey()+"\nrent="+match.PendingRent+"\nafter="+match.DefendedRent);Map02Production.Capture();Confirm();Map02Production.Capture();return;}
            if(match.Phase==MatchPhase.Result){EditorApplication.update-=drive;drive=null;throw new Exception("Defense run finished unexpectedly");}
            var choice=match.ChooseAiAction();string id=choice.Action==MatchAction.Roll?"Roll":choice.Action==MatchAction.Route?choice.EdgeId:choice.Action==MatchAction.Purchase?"Purchase":choice.Action==MatchAction.Upgrade?"Upgrade":"Pass";
            game.GetComponentsInChildren<Button>(false).Single(b=>b.name==id).onClick.Invoke();
        };EditorApplication.update+=drive;return new{started=true,seed};
    }
    [CliCommand("gp_prod02_skill_confirm","Invoke displayed skill button and verify real cost and cooldown.")]
    static object Confirm(){var game=UnityEngine.Object.FindFirstObjectByType<GP.Play01.Play01Game>();var match=game.Match;if(match.Phase!=MatchPhase.RentDefense)throw new Exception("No defense window");int actor=match.ActiveSeat,power=match.Seats[actor].Power,rent=match.DefendedRent;game.GetComponentsInChildren<Button>(false).Single(b=>b.name=="UseSkill").onClick.Invoke();if(match.Seats[actor].Power!=power-2||match.Seats[actor].SkillCooldownTurns!=2)throw new Exception("Skill not applied");File.WriteAllText("planning/evidence/P-PROD-02/skill-confirm.txt","PASS\npaid="+rent+"\npower="+match.Seats[actor].Power+"\ncooldown="+match.Seats[actor].SkillCooldownTurns);return new{paid=rent,power=match.Seats[actor].Power,cooldown=match.Seats[actor].SkillCooldownTurns};}
}
