// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Graybox;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class M04CliVerification
{
    private const string ScenePath = "Assets/GensokyoPartyM0Graybox/M0Graybox.unity";
    private const string FixturePath = "Packages/com.gensokyo.gamecore/Fixtures/board-v1.json";
    private const string EvidencePath = "planning/evidence/M0-04";

    [CliCommand("gp_m04_bind", "Bind the generated graybox scene to its pinned fixture.")]
    private static string Bind()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (scene.isDirty)
            throw new InvalidOperationException("The generated scene has unsaved changes.");
        GameObject root = scene.GetRootGameObjects().Single(item => item.name == "M0 Graybox");
        TextAsset fixture = AssetDatabase.LoadAssetAtPath<TextAsset>(FixturePath);
        TextAsset vectors = AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/session-v1.json");
        if (fixture == null || vectors == null)
            throw new InvalidOperationException("Cannot resolve the local package fixture.");
        GrayboxGame game = root.GetComponent<GrayboxGame>() ?? root.AddComponent<GrayboxGame>();
        game.SetContent(fixture, vectors);
        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save the generated scene.");
        return scene.path;
    }

    [CliCommand("gp_m04_reset", "Reset the playable scene to the fixed fixture and focus the Game view.")]
    private static object Reset()
    {
        GrayboxGame game = FindGame();
        Type gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gameView != null)
            EditorWindow.GetWindow(gameView).Focus();
        long start = (long)(Time.realtimeSinceStartupAsDouble * 1000);
        game.ResetMatch(() => (long)(Time.realtimeSinceStartupAsDouble * 1000) - start,
            Enumerable.Range(0, 32).Select(value => (byte)value).ToArray());
        return Inspect(game);
    }

    [CliCommand("gp_m04_roll", "Invoke the displayed roll button in the playable Game view.")]
    private static object Roll() => Click("Roll");

    [CliCommand("gp_m04_queue_space", "Queue a Space key state through the Unity Input System.")]
    private static object Space()
    {
        GrayboxGame game = FindGame();
        Keyboard keyboard = Keyboard.current ?? throw new InvalidOperationException("No Input System keyboard.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        return Inspect(game);
    }

    [CliCommand("gp_m04_choose_shortcut", "Invoke the displayed first shortcut button.")]
    private static object Choose() => Click("e03_06");

    [CliCommand("gp_m04_inspect", "Read presentation and authoritative public state of the live graybox.")]
    private static object Inspect() => Inspect(FindGame());

    [CliCommand("gp_m04_capture_screen", "Capture the composited Game view including turn controls.")]
    private static object Capture() => ProjectGameViewCapture.CaptureGameView(source: "screen");

    [CliCommand("gp_m04_report_windows", "Read the existing M0 Windows build report.")]
    private static object ReportWindows()
    {
        BuildReport report = BuildReport.GetLatestReport();
        if (report == null || report.summary.platform != BuildTarget.StandaloneWindows64 ||
            !report.summary.outputPath.Contains("M0-04-Windows-"))
            throw new InvalidOperationException("Latest report is not the M0 Windows player.");

        return new
        {
            report.summary.outputPath,
            result = report.summary.result.ToString(),
            report.summary.totalErrors,
            report.summary.totalWarnings,
            packedAssets = report.packedAssets.SelectMany(bundle => bundle.contents)
                .Where(item => item.sourceAssetPath.StartsWith("Packages/com.unity.ai.inference/", StringComparison.Ordinal) ||
                               item.sourceAssetPath.StartsWith("Packages/com.unity.pipeline/", StringComparison.Ordinal))
                .Select(item => new { item.sourceAssetPath, item.packedSize }).ToArray(),
            relevantMessages = report.steps.SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                .Select(message => message.content).ToArray()
        };
    }

    [CliCommand("gp_m04_build_windows", "Start a Windows x64 Mono local build of only the generated graybox scene.")]
    private static object Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Stop Play Mode and finish compilation before building.");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            throw new InvalidOperationException("Windows x64 support is unavailable in this Editor.");
        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
            throw new InvalidOperationException("The existing Windows scripting backend is not Mono.");

        string output = $"Builds/M0-04-Windows-{DateTime.Now:HHmmss}/GensokyoParty.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(EvidencePath + "/windows-build.txt", "result=Started");
        try
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            BuildSummary summary = report.summary;
            File.WriteAllLines(EvidencePath + "/windows-build.txt", new[]
            {
                "result=" + summary.result, "output=" + summary.outputPath, "platform=" + summary.platform,
                "bytes=" + summary.totalSize, "errors=" + summary.totalErrors, "warnings=" + summary.totalWarnings,
                "time=" + summary.totalTime
            });
            return new { output, scene = ScenePath, backend = "Mono", result = summary.result.ToString() };
        }
        catch (Exception error)
        {
            File.WriteAllLines(EvidencePath + "/windows-build.txt", new[] { "result=Failed", error.ToString() });
            throw;
        }
    }

    private static GrayboxGame FindGame()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play Mode first.");
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        return scene.GetRootGameObjects().Single(root => root.name == "M0 Graybox").GetComponent<GrayboxGame>();
    }

    private static object Click(string name)
    {
        GrayboxGame game = FindGame();
        Button button = game.GetComponentsInChildren<Button>().Single(item => item.name == name);
        if (!button.interactable)
            throw new InvalidOperationException($"Button {name} is unavailable.");
        button.onClick.Invoke();
        return Inspect(game);
    }

    private static object Inspect(GrayboxGame game) => new
    {
        game.View.Revision,
        game.View.TurnId,
        game.View.ActiveSeatId,
        phase = game.View.Phase.ToString(),
        seats = game.View.Seats.Select(seat => new { seat.SeatId, seat.NodeId }),
        game.IsAnimating,
        game.LastLandingText,
        time = Time.realtimeSinceStartupAsDouble
    };
}

// Keep project tools on public Unity APIs; Pipeline 1.0 made its capture implementation internal.
internal static class ProjectGameViewCapture
{
    internal static object CaptureGameView(int width = 1920, int height = 1080,
        string savePath = null, string source = "screen")
    {
        if (source != "screen") throw new ArgumentException("Only the composited Game View is supported.", nameof(source));
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode before capturing the Game View.");
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        var image = ScreenCapture.CaptureScreenshotAsTexture();
        if (image == null) throw new InvalidOperationException("The Game View has no rendered frame. Focus it and retry.");
        RenderTexture scaled = null;
        Texture2D output = null;
        var previous = RenderTexture.active;
        try
        {
            scaled = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(image, scaled);
            RenderTexture.active = scaled;
            output = new Texture2D(width, height, TextureFormat.RGB24, false);
            output.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            output.Apply();
            var png = output.EncodeToPNG();
            var path = savePath == null ? null : Path.GetFullPath(savePath);
            if (path != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, png);
            }
            return new { path, width, height, source, capturedWidth = image.width, capturedHeight = image.height,
                image = path == null ? Convert.ToBase64String(png) : null };
        }
        finally
        {
            RenderTexture.active = previous;
            if (scaled != null) RenderTexture.ReleaseTemporary(scaled);
            if (output != null) UnityEngine.Object.DestroyImmediate(output);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
