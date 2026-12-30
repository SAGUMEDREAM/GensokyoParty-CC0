// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GP.Play01;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class PaperCraftProduction
{
    private const string Root="Assets/GensokyoPartyMap02/Art/VisualV11";
    private const string ScenePath="Assets/GensokyoPartyMap02/Scenes/PMap02.unity";
    private const string Evidence="planning/evidence/P-PROD-03";
    private static bool building;

    [CliCommand("gp_paper_author","Bake authored meshes, materials and prefabs, then install the district in the existing scene.")]
    private static object Author()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||scene.isDirty||scene.path!=ScenePath)
            throw new InvalidOperationException("Open the saved PMap02 scene with Play stopped.");
        var game=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Play01Game>()).Single();
        Directory.CreateDirectory(Root+"/Models");
        Directory.CreateDirectory(Root+"/Materials");
        AssetDatabase.Refresh();
        var art=AssetDatabase.LoadAssetAtPath<Play01Art>("Assets/GensokyoPartyPlay01/Art/Play01Art.asset");
        var palette=PaperCraftModels.Palette.Select((color,i)=>{
            var path=Root+"/Materials/Pigment"+i.ToString("00")+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)
            {
                material=new Material(art.LitMaterial);
                AssetDatabase.CreateAsset(material,path);
            }
            material.color=color;
            material.SetFloat("_Smoothness",.03f);
            material.SetFloat("_SpecularHighlights",0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }).ToArray();

        var prefabs=new Dictionary<string,GameObject>();
        foreach(string name in PaperCraftModels.Names)
        {
            var asset=PaperCraftModels.Create(name,out int[] slots);
            string stem=Root+"/Models/"+name.Replace(" ","");
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(stem+".asset");
            if(mesh==null)
            {
                AssetDatabase.CreateAsset(asset,stem+".asset");
                mesh=asset;
            }
            else
            {
                EditorUtility.CopySerialized(asset,mesh);
                UnityEngine.Object.DestroyImmediate(asset);
            }
            var source=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            source.GetComponent<MeshFilter>().sharedMesh=mesh;
            source.GetComponent<MeshRenderer>().sharedMaterials=slots.Select(i=>palette[i]).ToArray();
            try{prefabs[name]=PrefabUtility.SaveAsPrefabAsset(source,stem+".prefab");}
            finally{UnityEngine.Object.DestroyImmediate(source);}
        }

        int count=0;
        var district=new GameObject("Paper Craft District");
        try
        {
            GameObject Place(string model,float x,float z,float angle=0,float scale=1,float y=0)
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[model],district.transform);
                instance.transform.SetLocalPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,angle,0));
                instance.transform.localScale=Vector3.one*scale;
                count++;
                return instance;
            }
            Place("Hakurei Hall",15.20f,8.75f,0,1.04f,.22f);
            Place("Hakurei Torii",15.85f,3.74f,0,.87f,.07f);
            Place("Stone Lantern",13.36f,3.88f,14,.81f,.05f);
            Place("Stone Lantern",18.25f,3.88f,-12,.81f,.05f);
            Place("Market Shop",30.20f,2.85f,39,1.02f,.10f);
            Place("Schoolhouse",31.43f,9.04f,31,.99f,.30f);
            Place("Mill House",23.40f,-5.36f,-14,.93f,.20f);
            Place("River Bridge",20,0,0,1);
            Place("Scarlet Manor",15.05f,31.26f,7,1.05f,.14f);
            Place("Forest Shop",38.40f,23.62f,44,.88f,.06f);
            Place("Temple Gate",5.91f,-5.34f,-19,.78f,.03f);
            Place("Hakurei Hall",-7.0f,42.2f,9,.79f,7.86f);
            Place("Cherry",10.74f,7.33f,-22,1.22f,.10f);
            Place("Cherry",18.92f,10.96f,50,1.25f,.10f);
            Place("Cherry",34.73f,7.08f,33,1.14f,.07f);
            Place("Broadleaf",8.65f,10.79f,54,1.17f);
            Place("Broadleaf",28.22f,12.10f,-41,.88f);
            Place("Broadleaf",32.35f,-5.58f,54,1.09f);
            Place("Broadleaf",8.60f,-8.27f,47,1.27f);

            // Existing graph coordinates drive the exclusion zone for background groves.
            var graph=GP.Graybox.BoardJson.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Packages/com.gensokyo.gamecore/Fixtures/board-v1.json"));
            bool Clear(float x,float z)
            {
                var point=new Vector2(x,z);
                return graph.Edges.All(edge=>
                {
                    var a=Play01Game.Map02Anchor(edge.FromNodeId);
                    var d=Play01Game.Map02Anchor(edge.ToNodeId)-a;
                    return Vector2.Distance(point,a+d*Mathf.Clamp01(Vector2.Dot(point-a,d)/d.sqrMagnitude))>4.3f;
                });
            }
            var rng=new System.Random(81311);
            var groves=new[]{
                (-20f,31f,9f,6f,16,"Pine"),(-31f,19f,7f,13f,29,"Bamboo"),
                (-32f,2f,12f,9f,14,"Pine"),(-24f,-17f,12f,8f,17,"Pine"),
                (5f,29f,6f,5f,14,"Pine"),(36f,31f,7f,6f,11,"Pine"),
                (45f,15f,5f,15f,18,"Broadleaf"),(35f,-12f,10f,6f,17,"Broadleaf"),
                (2f,14f,12f,6f,14,"Broadleaf"),(-5f,-19f,14f,7f,21,"Broadleaf"),
                (22f,32f,5f,5f,12,"Cherry"),(-21f,-13f,8f,5f,11,"Cherry")
            };
            var occupied=district.transform.Cast<Transform>().Select(t=>new Vector2(t.position.x,t.position.z)).ToList();
            foreach(var (x,z,w,d,trees,model) in groves)
            for(int i=0;i<trees;i++)
            {
                double angle=rng.NextDouble()*Math.PI*2;
                float radius=(float)Math.Sqrt(rng.NextDouble());
                float px=x+(float)Math.Cos(angle)*radius*w,pz=z+(float)Math.Sin(angle)*radius*d;
                var point=new Vector2(px,pz);
                if(!Clear(px,pz)||occupied.Any(p=>Vector2.Distance(p,point)<2.25f))continue;
                if((px>12&&px<38&&pz>-11&&pz<16)||(px>1&&px<19&&pz>32))continue;
                Place(model,px,pz,(float)rng.NextDouble()*360,.67f+(float)rng.NextDouble()*.50f,-.15f);
                occupied.Add(point);
            }

            string path=Root+"/Paper Craft District.prefab";
            var prefab=PrefabUtility.SaveAsPrefabAsset(district,path);
            var old=game.transform.Find(district.name);
            if(old!=null&&PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject)!=path)
                throw new InvalidOperationException("A different district object already exists.");
            if(old==null)PrefabUtility.InstantiatePrefab(prefab,game.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("The scene could not be saved.");
            AssetDatabase.SaveAssets();
            return new{scene=ScenePath,prefab=path,models=prefabs.Count,instances=count};
        }
        finally{UnityEngine.Object.DestroyImmediate(district);}
    }

    [CliCommand("gp_paper_opening","Start a real game from the V1.1 Game View for camera and layout inspection.")]
    private static object Opening()
    {
        var game=UnityEngine.Object.FindFirstObjectByType<Play01Game>();
        if(!EditorApplication.isPlaying||game==null||game.transform.Find("Paper Craft District")==null)
            throw new InvalidOperationException("Run the V1.1 PMap02 scene first.");
        game.StartMatch(Enumerable.Range(0,32).Select(i=>(byte)(i+18)).ToArray());
        return new{phase=game.Match.Phase.ToString(), node=game.Match.Seats[game.Match.ActiveSeat].Node};
    }

    [CliCommand("gp_paper_clearance","Check authored building and tree bounds against road and tile space.")]
    private static object Clearance()
    {
        var root=UnityEngine.Object.FindFirstObjectByType<Play01Game>().transform.Find("Paper Craft District");
        if(root==null)throw new InvalidOperationException("Open V1.1 PMap02.");
        var board=GP.Graybox.BoardJson.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(
            "Packages/com.gensokyo.gamecore/Fixtures/board-v1.json"));
        var hits=new List<string>();
        float clearance=float.PositiveInfinity;
        int checkedCount=0;
        foreach(var model in root.GetComponentsInChildren<MeshRenderer>())
        {
            if(model.name=="RiverBridge")continue;
            checkedCount++;
            var b=model.bounds;
            foreach(var edge in board.Edges)
            {
                var a=Play01Game.Map02Anchor(edge.FromNodeId);
                var p=Play01Game.Map02Anchor(edge.ToNodeId);
                float dx=Mathf.Max(0,Mathf.Max(Mathf.Min(a.x,p.x)-b.max.x,b.min.x-Mathf.Max(a.x,p.x)));
                float dz=Mathf.Max(0,Mathf.Max(Mathf.Min(a.y,p.y)-b.max.z,b.min.z-Mathf.Max(a.y,p.y)));
                float margin=new Vector2(dx,dz).magnitude;
                clearance=Mathf.Min(clearance,margin);
                if(margin<1.69f)
                    hits.Add($"{model.name} at {model.transform.position} vs {edge.Id}: {margin:F2} m");
            }
        }
        Directory.CreateDirectory(Evidence);
        File.WriteAllLines(Evidence+"/prefab-clearance.txt",new[]{
            $"meshes={checkedCount}",$"minimumCenterlineToBounds={clearance:F3}",$"conflicts={hits.Count}"
        }.Concat(hits));
        return new{meshes=checkedCount,clearance,hits};
    }
    [CliCommand("gp_paper_review","Build an internal Windows visual review player.")]
    private static object Review()=>Build("review");
    [CliCommand("gp_paper_final","Build a new internal V1.1 Windows player.")]
    private static object Final()=>Build("final");
    [CliCommand("gp_paper_delivery","Build the internal V1.1 Windows delivery player.")]
    private static object Delivery()=>Build("v11");
    [CliCommand("gp_tho_build","Build the internal Windows Quick36 exhibition player.")]
    private static object Quick()=>Build("quick36",true);
    [CliCommand("gp_grand_build","Build the internal Grand Tour Windows player.")]
    private static object GrandTour()=>Build("grand-tour",true);
    [CliCommand("gp_ecology_build","Build the V1.4 internal Windows player.")]
    private static object Ecology()=>Build("ecology",true);
    [CliCommand("gp_stage_build","Build the internal stage rehearsal player.")]
    private static object Stage()=>Build("stage21",true);
    [CliCommand("gp_stage_product_build","Build the integrated V2.4 Windows and portrait stage product.")]
    private static object StageProduct()=>Build("stage24",true);
    [CliCommand("gp_tho_stage_build","Build the THO production stage with separate, immutable evidence.")]
    private static object ThoStage()=>Build("stage-tho",true);
    [CliCommand("gp_tho_ui_import","Import only the authored THO UI surfaces with readable, crisp UI settings.")]
    private static object ThoUiImport(){
        AssetDatabase.Refresh();
        var files=Directory.GetFiles(Root+"/Resources/Paper11","Stage*.png");
        foreach(string file in files){
            var importer=(TextureImporter)AssetImporter.GetAtPath(file.Replace('\\','/'));
            importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
            importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return new{imported=files.Length,files};
    }
    private static object Build(string edition,bool quick=false)
    {
        if(building||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Editor busy.");
        if(Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s=>s.isDirty))
            throw new InvalidOperationException("Unsaved scenes preserved.");
        if(edition.StartsWith("stage",StringComparison.Ordinal)){
            // The gateway is published separately; stale controllers must never enter a new Player.
            var web=Directory.GetFiles("server/StagePreview/wwwroot","*",SearchOption.AllDirectories)
                .Select(p=>new[]{p,Path.Combine("output/stage-gateway/portrait",p.Substring("server/StagePreview/wwwroot".Length+1))})
                .Concat(new[]{new[]{"controller/stage-product.html","output/stage-gateway/stage-product.html"},new[]{"controller/stage.html","output/stage-gateway/stage.html"}});
            foreach(var pair in web)if(!File.Exists(pair[1])||!File.ReadAllBytes(pair[0]).SequenceEqual(File.ReadAllBytes(pair[1])))
                throw new InvalidOperationException("Stage gateway web assets are stale: "+pair[0]+". Run dotnet publish server/StageGateway/StageGateway.csproj -c Release -o output/stage-gateway before building.");
        }
        var output="Builds/P-PROD-03-Windows"+(edition=="final"?"":"-"+edition)+"/GensokyoParty.exe";
        var evidence=quick?"planning/evidence/THO-Product":Evidence;
        if(quick)output="Builds/THO-Quick36-"+DateTime.Now.ToString("MMdd-HHmmss")+"/GensokyoParty.exe";
        if(edition=="grand-tour"){output=output.Replace("THO-Quick36-", "GrandTour-"); evidence="planning/evidence/GrandTour";}
        if(edition=="ecology"){output=output.Replace("THO-Quick36-", "GrandTour-V14-"); evidence="planning/evidence/GrandTourV14";}
        if(edition=="stage21"){output=output.Replace("THO-Quick36-", "Stage-V21-");evidence="planning/evidence/StageV21";}
        if(edition=="stage24"){output=output.Replace("THO-Quick36-", "Stage-V24-");evidence="planning/evidence/StageProduct01";}
        if(edition=="stage-tho"){output=output.Replace("THO-Quick36-", "THO-Stage-");evidence="planning/evidence/THO-Stage/"+Path.GetFileName(Path.GetDirectoryName(output));}
        if(File.Exists(output))throw new IOException("Existing build preserved: "+output);
        Directory.CreateDirectory(evidence);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        building=true;
        int ticks=0;
        EditorApplication.CallbackFunction callback=null;
        callback=()=>{
            if(++ticks<3)return;
            EditorApplication.update-=callback;
            try
            {
                M05CliBuild.BeginUnusedInferenceScope();
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{ScenePath},target=BuildTarget.StandaloneWindows64,
                    locationPathName=output,extraScriptingDefines=edition.StartsWith("stage",StringComparison.Ordinal)?new[]{"GP_QUICK36","GP_STAGE","GP_PLAY01_BUILD_PROOF"}:quick?new[]{"GP_QUICK36","GP_PLAY01_BUILD_PROOF"}:new[]{"GP_PLAY01_BUILD_PROOF"},
                    options=BuildOptions.DetailedBuildReport
                });
                if(edition.StartsWith("stage",StringComparison.Ordinal)&&report.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded){
                    string dest=Path.Combine(Path.GetDirectoryName(output),"StageGateway");Directory.CreateDirectory(dest);
                    foreach(var source in Directory.GetFiles("output/stage-gateway","*",SearchOption.AllDirectories)){string rel=source.Substring("output/stage-gateway".Length+1);string to=Path.Combine(dest,rel);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(source,to,false);}
                }
                File.WriteAllText(evidence+"/build-"+edition+".txt",
                    $"result={report.summary.result}\nerrors={report.summary.totalErrors}\nwarnings={report.summary.totalWarnings}\ntime={report.summary.totalTime}\nbytes={report.summary.totalSize}\noutput={report.summary.outputPath}");
                File.WriteAllLines(evidence+"/messages-"+edition+".txt",report.steps.SelectMany(s=>s.messages)
                    .Where(m=>m.type==LogType.Error||m.type==LogType.Exception||m.type==LogType.Warning)
                    .Select(m=>m.type+": "+m.content));
            }
            catch(Exception e){File.WriteAllText(evidence+"/exception-"+edition+".txt",e.ToString());}
            finally{M05CliBuild.EndUnusedInferenceScope(evidence+"/stripped-"+edition+".tsv");building=false;}
        };
        EditorApplication.update+=callback;
        return new{queued=true,output};
    }
}
