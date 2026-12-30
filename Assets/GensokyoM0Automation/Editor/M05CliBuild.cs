// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;

internal static class M05CliBuild
{
    private const string ScenePath = "Assets/GensokyoPartyM0Graybox/M0Graybox.unity";
    private const string Evidence = "planning/evidence/M0-05";
    private const string AppUiEditorOnly = "APP_UI_EDITOR_ONLY";
    private const string AndroidSymbolsBaseline = Evidence + "/androidinput-symbols-before.txt";
    internal const string AndroidIdentifier = "com.gensokyoparty.m0";
    internal static List<string> StrippedCompute { get; private set; }
    internal static void BeginUnusedInferenceScope()
    {
        if(StrippedCompute!=null)throw new InvalidOperationException("Another scoped build is active.");
        StrippedCompute=new List<string>();
    }
    internal static void EndUnusedInferenceScope(string evidencePath)
    {
        var evidence=StrippedCompute;StrippedCompute=null;
        if(evidence!=null)File.WriteAllLines(evidencePath,evidence);
    }

    [CliCommand("gp_m05_switch_android", "Select Android in the existing M0 Editor.")]
    private static object SwitchAndroid() => Switch(BuildTargetGroup.Android, BuildTarget.Android);

    [CliCommand("gp_m05_switch_web", "Select Web in the existing M0 Editor.")]
    private static object SwitchWeb() => Switch(BuildTargetGroup.WebGL, BuildTarget.WebGL);

    [CliCommand("gp_m05_switch_windows", "Return the M0 Editor to its previous Windows target.")]
    private static object SwitchWindows() => Switch(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

    [CliCommand("gp_m05_target", "Read the current Editor build target and readiness.")]
    private static object Target() => new
    {
        target = EditorUserBuildSettings.activeBuildTarget.ToString(),
        compiling = EditorApplication.isCompiling,
        updating = EditorApplication.isUpdating,
        building = BuildPipeline.isBuildingPlayer
    };

    [CliCommand("gp_m05_android_settings", "Read non-secret Android settings changed by the M0 build.")]
    private static object AndroidSettings() => new
    {
        identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
        buildAppBundle = EditorUserBuildSettings.buildAppBundle,
        customKeystore = PlayerSettings.Android.useCustomKeystore,
        appUiEditorOnly = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Contains(AppUiEditorOnly)
    };

    [CliCommand("gp_m05_build_android", "Build the private M0 Android APK in the current Editor.")]
    private static object BuildAndroid() => Build(BuildTargetGroup.Android, BuildTarget.Android, "Android", "GensokyoParty.apk");

    [CliCommand("gp_m05_retry_android", "Retry once with the original Android SDK, Maven repositories and TLS.")]
    private static object RetryAndroid() => Build(BuildTargetGroup.Android, BuildTarget.Android, "AndroidRetry", "GensokyoParty.apk");

    [CliCommand("gp_m05_build_android_socks", "Build once through the explicitly authorized local SOCKS5 proxy.")]
    private static object BuildAndroidSocks()
    {
        if (File.Exists(Evidence + "/androidsocks-started.txt"))
            throw new InvalidOperationException("The scoped Android SOCKS build was already started.");
        return Build(BuildTargetGroup.Android, BuildTarget.Android, "AndroidSocks", "GensokyoParty.apk", useSocks: true);
    }

    [CliCommand("gp_m05_build_web", "Build the private M0 Web player in the current Editor.")]
    private static object BuildWeb() => Build(BuildTargetGroup.WebGL, BuildTarget.WebGL, "Web", "");

    [CliCommand("gp_m05_build_web_mesh", "Rebuild the private Web player with the collider-free incident visual.")]
    private static object BuildWebMesh() => Build(BuildTargetGroup.WebGL, BuildTarget.WebGL, "WebMesh", "");

    [CliCommand("gp_m05_prepare_android_input", "Temporarily exclude App UI from the Android M0 player.")]
    private static object PrepareAndroidInput()
    {
        EnsureIdle();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android || File.Exists(AndroidSymbolsBaseline))
            throw new InvalidOperationException("Select Android and preserve the original Android symbols checkpoint.");

        string before = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
        File.WriteAllText(AndroidSymbolsBaseline, before);
        string prepared = WithAppUiEditorOnly(before);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, prepared);
        return new { accepted = true, appUiEditorOnly = true };
    }

    [CliCommand("gp_m05_build_android_input", "Build the Android input fix using the existing official repositories.")]
    private static object BuildAndroidInput()
    {
        if (!File.Exists(AndroidSymbolsBaseline) || File.Exists(Evidence + "/androidinput-started.txt") ||
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) != WithAppUiEditorOnly(File.ReadAllText(AndroidSymbolsBaseline)))
            throw new InvalidOperationException("The scoped Android symbols must be prepared before the one-time build.");
        return Build(BuildTargetGroup.Android, BuildTarget.Android, "AndroidInput", "GensokyoParty.apk");
    }

    [CliCommand("gp_m05_restore_android_input", "Restore the exact Android scripting symbols captured before the input build.")]
    private static object RestoreAndroidInput()
    {
        EnsureIdle();
        string before = File.ReadAllText(AndroidSymbolsBaseline);
        string current = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
        if (current != before && current != WithAppUiEditorOnly(before))
            throw new InvalidOperationException("Android symbols changed elsewhere. The current project setting was preserved.");
        if (current != before)
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, before);
        return new { restored = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) == before };
    }

    [CliCommand("gp_m05_build_windows_current", "Build the current graybox as a private Windows x64 Mono player.")]
    private static object BuildWindowsCurrent() =>
        Build(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, "WindowsCurrent", "GensokyoParty.exe");

    private static string WithAppUiEditorOnly(string symbols) => symbols.Split(';').Contains(AppUiEditorOnly)
        ? symbols
        : string.IsNullOrEmpty(symbols) ? AppUiEditorOnly : symbols + ";" + AppUiEditorOnly;

    private static object Switch(BuildTargetGroup group, BuildTarget target)
    {
        EnsureIdle();
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
            throw new InvalidOperationException($"Build target {target} is unavailable.");
        bool accepted = EditorUserBuildSettings.activeBuildTarget == target ||
                        EditorUserBuildSettings.SwitchActiveBuildTargetAsync(group, target);
        return new { accepted, target = target.ToString() };
    }

    private static object Build(BuildTargetGroup group, BuildTarget target, string name, string file, bool useSocks = false)
    {
        EnsureIdle();
        if (EditorUserBuildSettings.activeBuildTarget != target)
            throw new InvalidOperationException($"Wait for the selected target {target} to become active.");
        var backend = target == BuildTarget.StandaloneWindows64 ? ScriptingImplementation.Mono2x : ScriptingImplementation.IL2CPP;
        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.FromBuildTargetGroup(group)) != backend)
            throw new InvalidOperationException($"Expected the existing {target} backend to be {backend}.");

        string folder = $"Builds/M0-05-{name}-{DateTime.Now:HHmmss}";
        if (Directory.Exists(folder))
            throw new IOException($"Preserve previous outputs. Already exists: {folder}");
        Directory.CreateDirectory(folder);
        string output = string.IsNullOrEmpty(file) ? folder : Path.Combine(folder, file);
        string stem = $"{Evidence}/{name.ToLowerInvariant()}";
        File.WriteAllLines(stem + "-started.txt", new[] { "result=Started", $"output={Path.GetFullPath(output)}", $"target={target}" });

        bool android = target == BuildTarget.Android;
        string oldIdentifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        bool oldBundle = EditorUserBuildSettings.buildAppBundle;
        bool oldCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        StrippedCompute = new List<string>();
        try
        {
            if (useSocks)
                M05AndroidSocks.Begin(stem + "-socks-scope.txt");
            if (android)
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidIdentifier);
                EditorUserBuildSettings.buildAppBundle = false;
                PlayerSettings.Android.useCustomKeystore = false;
                File.WriteAllLines(stem + "-configuration.txt", new[]
                {
                    $"identifier={AndroidIdentifier}", "signature=SDK debug", $"architecture={PlayerSettings.Android.targetArchitectures}",
                    $"minSdk={PlayerSettings.Android.minSdkVersion}", $"targetSdk={PlayerSettings.Android.targetSdkVersion}",
                    $"applicationEntry={PlayerSettings.Android.applicationEntry}"
                });
            }

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, targetGroup = group, target = target, locationPathName = output,
                options = BuildOptions.DetailedBuildReport, extraScriptingDefines = new[] { "GP_M0_BUILD_PROOF" }
            });
            BuildSummary summary = report.summary;
            File.WriteAllLines(stem + "-report.txt", new[]
            {
                $"result={summary.result}", $"output={summary.outputPath}", $"target={summary.platform}",
                $"bytes={summary.totalSize}", $"errors={summary.totalErrors}", $"warnings={summary.totalWarnings}",
                $"time={summary.totalTime}", report.SummarizeErrors()
            });
            File.WriteAllLines(stem + "-packed.txt", report.packedAssets.SelectMany(pack => pack.contents)
                .Where(item => item.sourceAssetPath.StartsWith("Packages/com.unity.ai.inference/", StringComparison.Ordinal) ||
                               item.sourceAssetPath.StartsWith("Packages/com.unity.pipeline/", StringComparison.Ordinal))
                .Select(item => $"{item.packedSize}\t{item.sourceAssetPath}").OrderBy(line => line, StringComparer.Ordinal));
            return new { result = summary.result.ToString(), output = summary.outputPath, stripped = StrippedCompute.Count };
        }
        catch (Exception error)
        {
            File.WriteAllLines(stem + "-report.txt", new[] { "result=Failed", error.ToString() });
            throw;
        }
        finally
        {
            try
            {
                if (useSocks)
                    M05AndroidSocks.End();
            }
            finally
            {
                if (android)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, oldIdentifier);
                    EditorUserBuildSettings.buildAppBundle = oldBundle;
                    PlayerSettings.Android.useCustomKeystore = oldCustomKeystore;
                }
                List<string> variants = StrippedCompute;
                StrippedCompute = null;
                File.WriteAllLines(stem + "-stripped-compute.tsv", variants);
            }
        }
    }

    private static void EnsureIdle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("The current Editor must be idle and outside Play Mode.");
    }
}

internal sealed class M05UnusedInferenceCompute : IPreprocessComputeShaders
{
    private const string InferenceCompute = "Packages/com.unity.ai.inference/Runtime/Core/Resources/InferenceEngine/ComputeShaders/";
    private const string SentisCompute = "Packages/com.unity.ai.inference/Runtime/Core/Resources/Sentis/ComputeShaders/";
    public int callbackOrder => int.MaxValue;

    public void OnProcessComputeShader(ComputeShader shader, string kernelName, IList<ShaderCompilerData> data)
    {
        List<string> evidence = M05CliBuild.StrippedCompute;
        if (evidence == null)
            return;
        string path = AssetDatabase.GetAssetPath(shader);
        if (!path.StartsWith(InferenceCompute, StringComparison.Ordinal) && !path.StartsWith(SentisCompute, StringComparison.Ordinal))
            return;
        evidence.Add($"{data.Count}\t{path}\t{kernelName}");
        data.Clear();
    }
}
