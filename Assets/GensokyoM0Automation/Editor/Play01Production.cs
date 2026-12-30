// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using GP.Play01;
using GP.Session;
using TMPro;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

[InitializeOnLoad]
internal static class Play01Production
{
    internal const string ScenePath="Assets/GensokyoPartyPlay01/Scenes/PPlay01.unity";
    internal const string Evidence="planning/evidence/P-PLAY-01";
    private const string TickKey="GP.Play01.EditorTick";
    private static double nextTick;
    static Play01Production(){EditorApplication.update+=Tick;}
    private static void Tick()
    {
        if(SessionState.GetBool(TickKey,false)&&EditorApplication.isPlaying&&!EditorApplication.isPaused&&EditorApplication.timeSinceStartup>=nextTick)
        {nextTick=EditorApplication.timeSinceStartup+.016;EditorApplication.QueuePlayerLoopUpdate();}
    }
    private static void Idle()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Wait for the current Editor operation.");
    }
    [CliCommand("gp_play_prepare_text", "Import installed TMP essentials without adding a dependency or opening a modal.")]
    private static object PrepareText()
    {
        Idle();Directory.CreateDirectory(Evidence);
        if(!Directory.Exists("Assets/TextMesh Pro"))TMP_PackageResourceImporter.ImportResources(true,false,false);
        return new{requested=true,package="existing com.unity.ugui 2.0.0",externalDependenciesAdded=0};
    }
    [CliCommand("gp_play_create", "Create an isolated local playable scene and its art catalog using native Unity APIs.")]
    private static object Create()
    {
        Idle();
        if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))throw new InvalidOperationException("Preserve unsaved scenes.");
        const string folder="Assets/GensokyoPartyPlay01";
        Directory.CreateDirectory(folder+"/Scenes");Directory.CreateDirectory(folder+"/Art");AssetDatabase.Refresh();
        const string fontPath=folder+"/Art/SourceHanSansSC-Play01.asset";
        var fontAsset=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
        if(fontAsset==null)
        {
            Font font=AssetDatabase.LoadAssetAtPath<Font>(V06ArtProduction.Art+"/fonts/SourceHanSansSC-Regular.otf");
            if(font==null)throw new FileNotFoundException("Import the licensed font first.");
            fontAsset=TMP_FontAsset.CreateFontAsset(font,64,6,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);
            fontAsset.name="SourceHanSansSC Play01";AssetDatabase.CreateAsset(fontAsset,fontPath);
            bool complete=fontAsset.TryAddCharacters(Play01Text.AllText,out string missing);
            if(!complete)throw new InvalidOperationException("Missing font characters: "+missing);
            AssetDatabase.AddObjectToAsset(fontAsset.material,fontAsset);
            foreach(var texture in fontAsset.atlasTextures)AssetDatabase.AddObjectToAsset(texture,fontAsset);
            EditorUtility.SetDirty(fontAsset);
        }
        const string artPath=folder+"/Art/Play01Art.asset";
        var art=AssetDatabase.LoadAssetAtPath<Play01Art>(artPath);
        if(art==null){art=ScriptableObject.CreateInstance<Play01Art>();AssetDatabase.CreateAsset(art,artPath);}
        art.Font=fontAsset;
        for(int i=0;i<8;i++)
        {
            art.Chibis[i]=AssetDatabase.LoadAssetAtPath<Sprite>(V06ArtProduction.Art+"/characters/"+Play01Art.CharacterIds[i]+"-chibi-neutral-v2.png");
            art.Portraits[i]=AssetDatabase.LoadAssetAtPath<Sprite>(V06ArtProduction.Art+"/characters/"+Play01Art.CharacterIds[i]+"-portrait-neutral-v2.png");
        }
        for(int i=0;i<6;i++)art.Dice[i]=AssetDatabase.LoadAssetAtPath<Sprite>(V06ArtProduction.Art+"/icons/ui/dice-"+(i+1)+".png");
        art.ModelIds=Directory.GetFiles(V06ArtProduction.Art+"/Models","*.prefab").Select(Path.GetFileNameWithoutExtension).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
        art.Models=art.ModelIds.Select(id=>AssetDatabase.LoadAssetAtPath<GameObject>(V06ArtProduction.Art+"/Models/"+id+".prefab")).ToArray();
        art.AudioIds=Directory.GetFiles(V06ArtProduction.Art+"/audio","*.wav").Select(Path.GetFileNameWithoutExtension).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
        art.Audio=art.AudioIds.Select(id=>AssetDatabase.LoadAssetAtPath<AudioClip>(V06ArtProduction.Art+"/audio/"+id+".wav")).ToArray();
        if(art.Chibis.Any(s=>s==null)||art.Portraits.Any(s=>s==null)||art.Dice.Any(s=>s==null)||art.Models.Length!=20||art.Audio.Length!=11)
            throw new InvalidOperationException("Incomplete art catalog.");
        EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
        if(File.Exists(ScenePath))throw new IOException("Preserve the existing playable scene.");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var game=new GameObject("P-PLAY-01 Local Game").AddComponent<Play01Game>();
        game.SetContent(AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/board-v1.json"),AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.gensokyo.gamecore/Fixtures/economy-v06.json"),art);
        EditorUtility.SetDirty(game);EditorSceneManager.SaveScene(scene,ScenePath);
        return new{scene=ScenePath,art=artPath,fontCharacters=fontAsset.characterTable.Count};
    }
    [CliCommand("gp_play_retain_materials", "Retain the explicit runtime shaders in the owned art catalog, without changing scenes.")]
    private static object RetainMaterials()
    {
        Idle();const string root="Assets/GensokyoPartyPlay01/Art/";
        var art=AssetDatabase.LoadAssetAtPath<Play01Art>(root+"Play01Art.asset");
        if(art==null)throw new FileNotFoundException("Create the art catalog first.");
        art.LitMaterial=RetainedMaterial(root+"BoardLit.mat","Universal Render Pipeline/Lit");
        art.UnlitMaterial=RetainedMaterial(root+"RouteUnlit.mat","Universal Render Pipeline/Unlit");
        art.TokenMaterial=RetainedMaterial(root+"CharacterSprite.mat","Sprites/Default");
        EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();return new{retained=3};
    }
    private static Material RetainedMaterial(string path,string shaderName)
    {
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material!=null)return material;
        var shader=Shader.Find(shaderName);if(shader==null)throw new InvalidOperationException("Missing shader: "+shaderName);
        material=new Material(shader);material.color=Color.white;
        if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.12f);
        AssetDatabase.CreateAsset(material,path);return material;
    }
    [CliCommand("gp_play_begin", "Start only the owned Play01 scene, keeping this Editor ticking during verification.")]
    private static object Begin()
    {
        Idle();
        if(SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Open PPlay01 first.");
        SessionState.SetBool(TickKey,true);
        var type=Type.GetType("UnityEditor.GameView,UnityEditor");
        if(type!=null)
        {
            var view=EditorWindow.GetWindow(type);SessionState.SetBool("GP.Play01.ViewWasMaximized",view.maximized);
            view.maximized=true;view.Focus();
        }
        EditorApplication.isPlaying=true;return new{requested=true};
    }
    [CliCommand("gp_play_status", "Inspect the real local game, legal UI sizes and authoritative state.")]
    private static object Status()
    {
        if(!EditorApplication.isPlaying)return new{playing=false,frame=Time.frameCount};
        var game=Find();Canvas.ForceUpdateCanvases();
        var texts=game.GetComponentsInChildren<TMP_Text>(false);
        foreach(var text in texts)text.ForceMeshUpdate();
        var match=game.Match;
        return new
        {
            playing=true,frame=Time.frameCount,time=Time.realtimeSinceStartupAsDouble,menu=game.OnMenu,animating=game.IsAnimating,
            phase=match?.Phase.ToString(),round=match?.Round,completedTurns=match?.CompletedTurns,revision=match?.Revision,
            active=match?.ActiveSeat,human=match?.HumanSeat,dice=match?.LastDice,
            seats=match?.Seats.Select(s=>new{s.Id,s.Node,cash=s.Wallet.Cash,debt=s.Wallet.Debt,s.Power,s.Fame}).ToArray(),
            properties=match?.Properties.Where(p=>p.OwnerSeat>=0).Select(p=>new{p.Definition.Node,p.OwnerSeat,p.Level,p.PurchasePaid,p.UpgradePaid}).ToArray(),
            eventSystems=UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length,
            buttons=game.GetComponentsInChildren<Button>(false).Select(b=>new{b.name,b.interactable,width=((RectTransform)b.transform).rect.width,height=((RectTransform)b.transform).rect.height}).ToArray(),
            overflow=texts.Where(t=>t.isTextOverflowing).Select(t=>new{t.name,t.text}).ToArray()
        };
    }
    [CliCommand("gp_play_click", "Invoke one currently displayed legal button; returns waiting during AI/animation.")]
    private static object Click()
    {
        var game=Find();
        if(game.OnMenu){ButtonNamed(game,"Start").onClick.Invoke();return Status();}
        if(game.Match.Phase==MatchPhase.Result)return Status();
        if(game.IsAnimating||game.Match.ActiveSeat!=game.Match.HumanSeat)return new{waiting=true};
        var choice=game.Match.ChooseAiAction();
        string id=choice.Action==MatchAction.Roll?"Roll":choice.Action==MatchAction.Route?choice.EdgeId:choice.Action==MatchAction.Purchase?"Purchase":choice.Action==MatchAction.Upgrade?"Upgrade":"Pass";
        var button=ButtonNamed(game,id);button.onClick.Invoke();return Status();
    }
    [CliCommand("gp_play_fixed_seed", "Reset the owned verification run to an explicit reproducible seed; changes no rules or dice.")]
    private static object FixedSeed(){Find().StartMatch(Enumerable.Range(0,32).Select(i=>(byte)(i+18)).ToArray());return Status();}
    [CliCommand("gp_play_restart", "Invoke the actual result-screen restart button.")]
    private static object Restart(){ButtonNamed(Find(),"Restart").onClick.Invoke();return Status();}
    [CliCommand("gp_play_fast", "Toggle the displayed presentation-speed button.")]
    private static object Fast(){ButtonNamed(Find(),"Speed").onClick.Invoke();return Status();}
    [CliCommand("gp_play_capture", "Save the actual composited Game View with its current phase.")]
    private static object Capture()
    {
        var game=Find();string phase=game.OnMenu?"menu":game.Match.Phase.ToString().ToLowerInvariant();
        string relative=Evidence+"/play-"+phase+".png";
        var captured=ProjectGameViewCapture.CaptureGameView(1920,1080,savePath:relative,source:"screen");
        // Pipeline 0.5 resolves saved captures under Assets; relocate only this
        // task-owned evidence via native AssetDatabase, not production resources.
        string inside="Assets/"+relative;
        if(File.Exists(inside)){Directory.CreateDirectory(Evidence);File.Copy(inside,relative,true);AssetDatabase.DeleteAsset(inside);}
        return new{capture=captured,evidence=Path.GetFullPath(relative)};
    }
    [CliCommand("gp_play_stop", "End only the owned Play01 verification session and its update override.")]
    private static object Stop()
    {
        if(SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Different scene; preserve it.");
        SessionState.SetBool(TickKey,false);EditorApplication.isPlaying=false;
        var type=Type.GetType("UnityEditor.GameView,UnityEditor");if(type!=null)EditorWindow.GetWindow(type).maximized=SessionState.GetBool("GP.Play01.ViewWasMaximized",false);
        return new{requested=true};
    }
    private static Play01Game Find()=>UnityEngine.Object.FindFirstObjectByType<Play01Game>()??throw new InvalidOperationException("Play01 game is not running.");
    private static Button ButtonNamed(Play01Game game,string id)=>game.GetComponentsInChildren<Button>(false).Single(b=>b.name==id);
}
