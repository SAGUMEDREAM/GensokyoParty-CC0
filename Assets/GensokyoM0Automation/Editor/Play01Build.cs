// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class Play01Build
{
    private const string Evidence=Play01Production.Evidence;
    private const string AndroidSymbols=Evidence+"/android-symbols-before.txt";
    [CliCommand("gp_play_build_windows", "Queue one internal Windows build, returning before the build starts.")]
    private static object Windows()=>Queue(BuildTarget.StandaloneWindows64,"Windows","GensokyoParty.exe");
    [CliCommand("gp_play_android_prepare", "Temporarily exclude the already diagnosed App UI Android startup dependency.")]
    private static object PrepareAndroid()
    {
        Idle();Directory.CreateDirectory(Evidence);
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)throw new InvalidOperationException("Select Android first.");
        string before=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
        if(File.Exists(AndroidSymbols))throw new InvalidOperationException("An existing symbol checkpoint needs inspection.");
        File.WriteAllText(AndroidSymbols,before);PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android,WithAppUi(before));
        return new{prepared=true};
    }
    [CliCommand("gp_play_build_android", "Queue the isolated internal Play01 APK with system-default Gradle SOCKS and TLS.")]
    private static object Android()
    {
        if(!File.Exists(AndroidSymbols)||PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android)!=WithAppUi(File.ReadAllText(AndroidSymbols)))
            throw new InvalidOperationException("Prepare the scoped Android symbols first.");
        return Queue(BuildTarget.Android,"Android","GensokyoParty.apk",immediate:true);
    }
    [CliCommand("gp_play_android_restore", "Restore the exact Android symbols, preserving a conflicting external edit.")]
    private static object RestoreAndroid()
    {
        Idle();string before=File.ReadAllText(AndroidSymbols),current=PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
        if(current!=before&&current!=WithAppUi(before))throw new InvalidOperationException("Symbols changed elsewhere; preserved.");
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android,before);return new{restored=true};
    }
    private static string WithAppUi(string text)=>text.Split(';').Contains("APP_UI_EDITOR_ONLY")?text:string.IsNullOrEmpty(text)?"APP_UI_EDITOR_ONLY":text+";APP_UI_EDITOR_ONLY";
    private static object Queue(BuildTarget target,string label,string filename,bool immediate=false)
    {
        Idle();if(EditorUserBuildSettings.activeBuildTarget!=target)throw new InvalidOperationException("Wait for target switch.");
        Directory.CreateDirectory(Evidence);string output=$"Builds/P-PLAY-01-{label}-{DateTime.Now:HHmmss}/{filename}";
        if(Directory.Exists(Path.GetDirectoryName(output)))throw new IOException("Preserve existing artifacts.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        string stem=Evidence+"/"+label.ToLowerInvariant();
        File.WriteAllText(stem+"-started.txt",$"output={Path.GetFullPath(output)}\ntarget={target}\n");
        SessionState.SetBool("GP.Play01.BuildQueued",true);
        if(immediate)Build(target,output,stem);
        else EditorApplication.delayCall+=()=>Build(target,output,stem);
        return new{queued=!immediate,output=Path.GetFullPath(output),report=stem+"-report.txt"};
    }
    private static void Build(BuildTarget target,string output,string stem)
    {
        File.WriteAllText(stem+"-invoked.txt",DateTime.Now.ToString("O"));
        string identifier=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        bool bundle=EditorUserBuildSettings.buildAppBundle,keystore=PlayerSettings.Android.useCustomKeystore;
        // This isolated scene uses no inference. Reuse the existing package/path-bounded stripper.
        M05CliBuild.BeginUnusedInferenceScope();
        try
        {
            if(target==BuildTarget.Android)
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.gensokyoparty.play01");
                EditorUserBuildSettings.buildAppBundle=false;PlayerSettings.Android.useCustomKeystore=false;
            }
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{Play01Production.ScenePath},target=target,targetGroup=target==BuildTarget.Android?BuildTargetGroup.Android:BuildTargetGroup.Standalone,
                locationPathName=output,options=BuildOptions.DetailedBuildReport,extraScriptingDefines=new[]{"GP_PLAY01_BUILD_PROOF"}
            });
            var summary=report.summary;
            File.WriteAllLines(stem+"-report.txt",new[]{"result="+summary.result,"output="+summary.outputPath,"target="+summary.platform,"bytes="+summary.totalSize,"errors="+summary.totalErrors,"warnings="+summary.totalWarnings,"time="+summary.totalTime,report.SummarizeErrors()});
            File.WriteAllLines(stem+"-steps.txt",report.steps.Select(s=>$"{s.name}\t{s.duration.TotalSeconds:F3}s"));
        }
        catch(Exception error){File.WriteAllText(stem+"-report.txt","result=Exception\n"+error);Debug.LogException(error);}
        finally
        {
            M05CliBuild.EndUnusedInferenceScope(stem+"-stripped-compute.tsv");
            if(target==BuildTarget.Android){PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,identifier);EditorUserBuildSettings.buildAppBundle=bundle;PlayerSettings.Android.useCustomKeystore=keystore;}
            SessionState.SetBool("GP.Play01.BuildQueued",false);
        }
    }
    private static void Idle()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer||SessionState.GetBool("GP.Play01.BuildQueued",false))
            throw new InvalidOperationException("Wait for the existing Editor operation; do not duplicate the build.");
    }
}
