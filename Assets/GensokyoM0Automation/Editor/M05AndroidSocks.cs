// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor.Android;
using UnityEngine;

internal sealed class M05AndroidSocks : IPostGenerateGradleAndroidProject
{
    private const string Properties = "\nsystemProp.socksProxyHost=127.0.0.1\nsystemProp.socksProxyPort=7890\n" +
        "systemProp.socksProxyVersion=5\n";
    private static string evidence;
    private static string scopedFile;
    private static byte[] original;
    private static byte[] applied;
    private static DateTime originalWriteTime;

    public int callbackOrder => int.MaxValue;

    internal static void Begin(string evidencePath)
    {
        if (evidence != null)
            throw new InvalidOperationException("An Android SOCKS scope is already active.");
        evidence = evidencePath;
        File.WriteAllText(evidence, "requested=SOCKS5 127.0.0.1:7890\n");
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (evidence == null)
            return;
        if (scopedFile != null)
            throw new InvalidOperationException("The Android Gradle callback ran more than once in this scope.");

        string actual = Path.GetFullPath(Path.Combine(Path.GetFullPath(path), "..", "gradle.properties"));
        string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "Bee", "Android", "Prj",
            "IL2CPP", "Gradle", "gradle.properties"));
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only the current project's generated Android Gradle root is authorized.");

        byte[] baseline = File.ReadAllBytes(actual);
        if (Encoding.UTF8.GetString(baseline).IndexOf("socksproxy", StringComparison.OrdinalIgnoreCase) >= 0)
            throw new InvalidOperationException("Generated Gradle properties already contain a SOCKS setting.");

        original = baseline;
        originalWriteTime = File.GetLastWriteTimeUtc(actual);
        applied = original.Concat(Encoding.ASCII.GetBytes(Properties)).ToArray();
        scopedFile = actual;
        File.AppendAllText(scopedFile, Properties, Encoding.ASCII);
        File.AppendAllLines(evidence, new[] { $"path={scopedFile}", $"beforeSha256={Hash(original)}", $"appliedSha256={Hash(applied)}" });
    }

    internal static void End()
    {
        try
        {
            if (scopedFile == null)
            {
                File.AppendAllText(evidence, "applied=false\n");
                return;
            }
            byte[] current = File.ReadAllBytes(scopedFile);
            if (!current.SequenceEqual(applied))
            {
                File.AppendAllLines(evidence, new[] { "restored=false, generated file changed", $"currentSha256={Hash(current)}" });
                return;
            }
            File.WriteAllBytes(scopedFile, original);
            File.SetLastWriteTimeUtc(scopedFile, originalWriteTime);
            byte[] restored = File.ReadAllBytes(scopedFile);
            File.AppendAllLines(evidence, new[] { $"restored={restored.SequenceEqual(original)}", $"restoredSha256={Hash(restored)}" });
        }
        finally
        {
            evidence = null;
            scopedFile = null;
            original = null;
            applied = null;
        }
    }

    private static string Hash(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }
}
