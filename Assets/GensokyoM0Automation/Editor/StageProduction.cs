// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.IO;
using GP.Play01;
using GensokyoParty.Quick36;
using Unity.Pipeline.Commands;
using UnityEngine;

internal static class StageProduction
{
    [CliCommand("gp_stage_art_audit","Inspect actual renderer materials and styled UI in the owned play session.")]
    static object Audit(){
        if(Game==null)throw new InvalidOperationException("Open stage play first.");
        var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var images=UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None);
        var fonts=UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None);
        var particles=UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
        var bad=renderers.SelectMany(r=>r.sharedMaterials.Where(m=>m==null||m.name.StartsWith("Default-Material",StringComparison.Ordinal)).Select(m=>r.name)).Distinct().ToArray();
        var unstyled=images.Where(i=>i.sprite==null&&(i.color==Color.white||i.color==Color.gray)).Select(i=>i.name).ToArray();
        var result=new{frame=Time.frameCount,renderers=renderers.Length,defaultMaterials=bad,unstyledPanels=unstyled,
            imageCount=images.Length,preservesSpriteColour=images.Count(i=>i.sprite!=null&&i.color==Color.white),
            fonts=fonts.Select(t=>t.font.name).Distinct().ToArray(),defaultText=fonts.Where(t=>t.fontSize==36&&t.color==Color.white).Select(t=>t.name).ToArray(),
            particles=particles.Select(p=>new{name=p.name,colour=ColorUtility.ToHtmlStringRGBA(p.main.startColor.color)}).ToArray(),
            skybox=RenderSettings.skybox?.name};
        File.WriteAllText("planning/evidence/StageProduct01/material-audit.json",JsonUtility.ToJson(new AuditResult{rendererCount=renderers.Length,defaultMaterials=bad,unstyledPanels=unstyled},true));
        return result;
    }
    [Serializable] sealed class AuditResult{public int rendererCount;public string[] defaultMaterials,unstyledPanels;}
    [CliCommand("gp_stage_capture","Capture the actual composited stage Game View using the locked Pipeline API.")]
    static object Capture(){
        if(Game==null)throw new InvalidOperationException("Open stage play first.");
        string rel="output/stage-product-01/stage-"+DateTime.Now.ToString("HHmmss")+".png",path=Path.GetFullPath(rel);
        var result=ProjectGameViewCapture.CaptureGameView(1600,900,savePath:rel,source:"screen");
        if(File.Exists("Assets/"+rel)){Directory.CreateDirectory(Path.GetDirectoryName(path));File.Copy("Assets/"+rel,path,false);UnityEditor.AssetDatabase.DeleteAsset("Assets/"+rel);}
        return new{path,result,frame=Time.frameCount,background=Application.runInBackground};
    }
    [CliCommand("gp_stage_product_start","Start the normal single-player stage product for native inspection.")]
    static object Solo(){Game.BeginStageSolo();return new{started=true};}
    [CliCommand("gp_stage_product_overview","Inspect the real board panorama.")]
    static object Overview(){if(!Game.StageRoom.Paused)Game.StageHost("pause");Game.SetOverview(true);return new{overview=true};}
    [CliCommand("gp_stage_product_follow","Inspect the real board follow view.")]
    static object Follow(){Game.SetOverview(false);return new{overview=false};}
    [CliCommand("gp_stage_economy","Load the explicitly labeled economic rehearsal fixture.")]
    static object Economy(){Game.Fast=true;Game.BeginStageScenario("economy");return new{scenario="economy"};}
    [CliCommand("gp_stage_route","Load the explicitly labeled route rehearsal fixture.")]
    static object Route(){Game.Fast=true;Game.BeginStageScenario("route");return new{scenario="route"};}
    [CliCommand("gp_stage_restart","Return to the stage lobby with new credentials.")]
    static object Restart(){Game.Restart();return new{restarted=true};}
    static Quick36Game Game=>UnityEngine.Object.FindFirstObjectByType<Quick36Game>();
    [CliCommand("gp_stage_open","Open stage mode in the owned play session.")]
    static object Open(){
        if(Game==null){var p=UnityEngine.Object.FindFirstObjectByType<Play01Game>();p.GetType().GetMethod("OpenQuick36",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(p,null);return new{openedQuick=true};}
        Game.OpenStage();return new{stage=true};
    }
    [CliCommand("gp_stage_network","Start the local stage gateway.")]
    static object Network(){Game.StartStageNetwork();return new{url=Game.StageAddress};}
    [CliCommand("gp_stage_start","Start seeded stage QA after real browser claims.")]
    static object Begin(){Game.Fast=true;Game.BeginStage(21);return new{started=true};}
    [CliCommand("gp_stage_status","Read public stage status without private credentials.")]
    static object Status(){var g=Game;return new{url=g.StageAddress,error=g.StageError,busy=g.StageBusy,phase=g.Match?.Phase,turn=g.Turn,finished=g.Finished,cash=g.Match?.Seats.Select(s=>s.Cash).ToArray(),options=g.Match?.Options.Select(o=>o.Id).ToArray()};}
}
