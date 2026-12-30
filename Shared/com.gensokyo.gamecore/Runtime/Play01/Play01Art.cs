// SPDX-License-Identifier: CC0-1.0
using System;
using TMPro;
using UnityEngine;

namespace GP.Play01
{
    public sealed class Play01Art : ScriptableObject
    {
        public TMP_FontAsset Font;
        public Material LitMaterial,UnlitMaterial,TokenMaterial;
        public Sprite[] Chibis=new Sprite[8];
        public Sprite[] Portraits=new Sprite[8];
        public Sprite[] Dice=new Sprite[6];
        public string[] ModelIds=Array.Empty<string>();
        public GameObject[] Models=Array.Empty<GameObject>();
        public string[] AudioIds=Array.Empty<string>();
        public AudioClip[] Audio=Array.Empty<AudioClip>();
        public static readonly string[] CharacterIds={"reimu","marisa","sakuya","cirno","sanae","youmu","nitori","yukari"};
        public GameObject Model(string id)=>Models[Array.IndexOf(ModelIds,id)];
        public AudioClip Sound(string id)=>Audio[Array.IndexOf(AudioIds,id)];
    }
}
