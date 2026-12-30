// SPDX-License-Identifier: CC0-1.0
using System;
using GP.Domain;
using GP.Graybox;
using UnityEditor;
using UnityEngine;

namespace GP.BoardAuthoring
{
    public static class BoardFixture
    {
        public const string PackageRoot = "Packages/com.gensokyo.gamecore";
        public const string BoardPath = PackageRoot + "/Fixtures/board-v1.json";

        public static T ReadJson<T>(string path)
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null)
                throw new InvalidOperationException($"Required JSON asset is missing: {path}");
            return JsonUtility.FromJson<T>(asset.text);
        }

        public static BoardGraph ReadBoard() => BoardJson.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(BoardPath));
    }
}
