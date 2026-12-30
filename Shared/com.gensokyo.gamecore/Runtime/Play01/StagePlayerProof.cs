// SPDX-License-Identifier: CC0-1.0
#if GP_STAGE && GP_PLAY01_BUILD_PROOF
using System;
using System.IO;
using System.Linq;
using GP.Session;
using UnityEngine;

namespace GensokyoParty.Quick36
{
    // Internal native validation only, explicitly enabled by command line. No LAN host commands.
    public sealed class StagePlayerProof : MonoBehaviour
    {
        string folder;Quick36Game game;float nextWrite;long previous=-1;int previousTurn=-1,pendingSurvey=-1,pendingSurveyFrame;string snap="";
        readonly System.Collections.Generic.List<float> frameTimes=new System.Collections.Generic.List<float>();
        readonly System.Collections.Generic.Dictionary<Renderer,MeshCollider> sightColliders=new System.Collections.Generic.Dictionary<Renderer,MeshCollider>();
        [Serializable] sealed class Status
        {
            public string url="",error="",phase="lobby",message="";
            public bool busy,finished,started;
            public int turn,attacks,defenses,tolls,rents,purchases,upgrades,deliveries;
            public long version;
            public int frame;
            public float fps,frameP95Ms;
            public int[] cash=Array.Empty<int>(),scores=Array.Empty<int>(),ranks=Array.Empty<int>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){if(Environment.GetCommandLineArgs().Contains("-gp-stage-proof"))new GameObject("Stage native proof").AddComponent<StagePlayerProof>();}
        void Start()
        {
            var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-gp-output");
            folder=Path.GetFullPath(at>=0?args[at+1]:"planning/evidence/StageV21/native");Directory.CreateDirectory(folder);
        }
        void Update()
        {
            if(game==null){game=FindFirstObjectByType<Quick36Game>();if(game==null)return;game.Fast=true;game.OpenStage();game.StartStageNetwork();}
            if(Time.unscaledDeltaTime>0){frameTimes.Add(Time.unscaledDeltaTime);if(frameTimes.Count>600)frameTimes.RemoveAt(0);}
            string control=Path.Combine(folder,"control.txt");
            if(File.Exists(control)){
                string cmd;
                // The publisher atomically renames a closed file; allow Windows rename handles.
                using(var stream=new FileStream(control,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var reader=new StreamReader(stream))cmd=reader.ReadToEnd().Trim();
                File.Delete(control);
                if(cmd=="start")game.BeginStage(21);
                else if(cmd.StartsWith("ui:",StringComparison.Ordinal)){
                    string caption=cmd.Substring(3);
                    var button=FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b=>b.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text==caption));
                    if(!button.interactable)throw new InvalidOperationException("UI button disabled: "+caption);
                    button.onClick.Invoke();
                }
                else if(cmd.StartsWith("button:",StringComparison.Ordinal)){
                    var parts=cmd.Split(new[]{':'},3);string action=parts[1],caption=parts[2];
                    var button=FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b=>b.GetComponentInChildren<TMPro.TMP_Text>().text==caption);
                    var events=UnityEngine.EventSystems.EventSystem.current;
                    var pointer=new UnityEngine.EventSystems.PointerEventData(events){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
                    if(action=="select")events.SetSelectedGameObject(button.gameObject);
                    else if(action=="press"){button.OnPointerEnter(pointer);button.OnPointerDown(pointer);}
                    else {button.OnPointerUp(pointer);button.OnPointerExit(pointer);events.SetSelectedGameObject(null);}
                }
                else if(cmd=="solo")game.BeginStageSolo();
                else if(cmd.StartsWith("lot:",StringComparison.Ordinal)){
                    var n=game.Match.Board.Single(n=>n.Id==cmd.Substring(4));
                    game.World.InspectRegion(new Vector3(n.X,1,n.Z),7);
                }
                else if(cmd.StartsWith("survey:",StringComparison.Ordinal)){
                    var nodes=game.Match.Board;int index=Array.FindIndex(nodes,n=>n.Id==cmd.Substring(7));
                    if(index<0)throw new InvalidOperationException("Unknown survey lot "+cmd);
                    for(int i=0;i<nodes.Length;i++)if(nodes[i].Kind=="property")game.World.SetOwnership(i,-1,0);
                    game.World.SetOwnership(index,0,3);
                    game.World.InspectRegion(new Vector3(nodes[index].X,1,nodes[index].Z),7);
                    pendingSurvey=index;pendingSurveyFrame=Time.frameCount;
                    snap="survey-"+nodes[index].Id;
                }
                else if(cmd.StartsWith("inspect:",StringComparison.Ordinal)){
                    game.SetOverview(true);string region=cmd.Substring(8);
                    var focus=region=="shrine"?new Vector3(5,1,7):region=="village"?new Vector3(26,1,6):region=="forest"?new Vector3(44,2,-10):region=="manor"?new Vector3(74,3,16):region=="mountain"?new Vector3(80,13,53):new Vector3(49,1,62);
                    game.World.InspectRegion(focus,region=="mountain"?18:13);
                }
                else if(cmd.StartsWith("scenario:",StringComparison.Ordinal))game.BeginStageScenario(cmd.Substring(9));
                else if(cmd=="restart")game.Restart();
                else if(cmd.StartsWith("host:",StringComparison.Ordinal))game.StageHost(cmd.Substring(5));
                else if(cmd=="finish-round")game.Match.FinishAfterRound();
                else if(cmd=="auto")game.AutoAct();
                else if(cmd=="auto-human"){if(game.HumanTurn)game.AutoAct();}
                else if(cmd=="tempo:normal")game.Fast=false;
                else if(cmd.StartsWith("size:",StringComparison.Ordinal)){
                    var size=cmd.Substring(5).Split('x');Screen.SetResolution(int.Parse(size[0]),int.Parse(size[1]),FullScreenMode.Windowed);
                }
                else if(cmd.StartsWith("layout:",StringComparison.Ordinal))CaptureLayout(cmd.Substring(7));
                else if(cmd.StartsWith("board:",StringComparison.Ordinal))CaptureBoard(cmd.Substring(6));
                else if(cmd.StartsWith("materials:",StringComparison.Ordinal))CaptureArt(cmd.Substring(10));
                else if(cmd.StartsWith("effect:",StringComparison.Ordinal)){string name=cmd.Substring(7);CaptureFeedback(name);CaptureLayout(name);snap=name;}
                else if(cmd=="overview")game.SetOverview(true);
                else if(cmd=="follow")game.SetOverview(false);
                else if(cmd=="quit")Application.Quit();
                else if(cmd.StartsWith("capture:",StringComparison.Ordinal))snap=cmd.Substring(8);
            }
            if(snap.Length>0){ScreenCapture.CaptureScreenshot(Path.Combine(folder,snap+".png"));snap="";}
            if(pendingSurvey>=0&&Time.frameCount>=pendingSurveyFrame+3){
                File.AppendAllText(Path.Combine(folder,"property-positions.tsv"),game.World.PropertyPlacementReport(pendingSurvey)+Environment.NewLine);
                pendingSurvey=-1;
            }
            if(Time.unscaledTime<nextWrite)return;nextWrite=Time.unscaledTime+.15f;
            var g=game.Match;var state=new Status{url=game.StageAddress,error=game.StageError,busy=game.StageBusy,finished=game.Finished,started=g!=null,version=game.StageRoom.Version,frame=Time.frameCount};
            if(frameTimes.Count>30){state.fps=1/frameTimes.Average();state.frameP95Ms=frameTimes.OrderBy(t=>t).ElementAt((int)(frameTimes.Count*.95f))*1000;}
            if(g!=null){
                state.phase=g.Phase;state.turn=g.Turn;state.message=g.Message;state.cash=g.Seats.Select(s=>s.Cash).ToArray();
                state.scores=Enumerable.Range(0,4).Select(g.Score).ToArray();state.ranks=Enumerable.Range(0,4).Select(g.Rank).ToArray();
                state.attacks=g.Attacks;state.defenses=g.Defenses;state.tolls=g.TollPayments;state.rents=g.RentPayments;state.purchases=g.Purchases;state.upgrades=g.Upgrades;state.deliveries=g.Deliveries;
                if(g.Revision!=previous||g.Turn!=previousTurn){File.AppendAllText(Path.Combine(folder,"ledger.jsonl"),JsonUtility.ToJson(state)+"\n");previous=g.Revision;previousTurn=g.Turn;}
            }
            string temp=Path.Combine(folder,"status.tmp");File.WriteAllText(temp,JsonUtility.ToJson(state));
            string final=Path.Combine(folder,"status.json");File.Copy(temp,final,true);
        }
        [Serializable] sealed class LayoutRegion{public string name;public Rect rect;}
        [Serializable] sealed class LayoutButton{
            public string text,transition,normal,pressed,selected,disabled,shown;public Rect rect;public bool interactable;
        }
        [Serializable] sealed class Layout{
            public int width,height,frame,seatCards;public Rect camera;
            public LayoutRegion[] regions;public LayoutButton[] buttons;public string[] overflow,texts;
        }
        static Rect ScreenRect(RectTransform transform){
            var corners=new Vector3[4];transform.GetWorldCorners(corners);
            return new Rect(corners[0].x,corners[0].y,corners[2].x-corners[0].x,corners[2].y-corners[0].y);
        }
        void CaptureLayout(string name){
            Canvas.ForceUpdateCanvases();
            var text=FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None);
            foreach(var t in text)t.ForceMeshUpdate();
            var rects=FindObjectsByType<RectTransform>(FindObjectsSortMode.None);
            var layout=new Layout{width=Screen.width,height=Screen.height,frame=Time.frameCount,camera=game.World.ViewCamera.pixelRect,
                texts=text.Select(t=>t.text).ToArray(),
                seatCards=rects.Count(r=>r.name.StartsWith("StageSeat",StringComparison.Ordinal)&&r.name!="StageSeats"),
                regions=rects.Where(r=>new[]{"StageSeats","StageStatus","StageBoard","StageEvent","StageControls"}.Contains(r.name))
                    .Select(r=>new LayoutRegion{name=r.name,rect=ScreenRect(r)}).ToArray(),
                buttons=FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
                    .Select(b=>new LayoutButton{text=b.GetComponentInChildren<TMPro.TMP_Text>().text,rect=ScreenRect(b.GetComponent<RectTransform>()),interactable=b.interactable,
                        transition=b.transition.ToString(),normal=b.image.sprite?.name,pressed=b.spriteState.pressedSprite?.name,
                        selected=b.spriteState.selectedSprite?.name,disabled=b.spriteState.disabledSprite?.name,shown=b.image.overrideSprite?.name}).ToArray(),
                overflow=text.Where(t=>t.isTextOverflowing).Select(t=>t.text).ToArray()};
            File.WriteAllText(Path.Combine(folder,name+"-layout.json"),JsonUtility.ToJson(layout,true));
        }
        [Serializable] sealed class FeedbackAudio{
            public string name,clip;public bool playing,muted;public float volume,time,length;
        }
        [Serializable] sealed class FeedbackProof{
            public int frame,raw,steps,burstStyle,particles;public string caption;public bool dieVisible;public int[] cashChanges;public FeedbackAudio[] audio;
        }
        void CaptureFeedback(string name){
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            T GameValue<T>(string field)=>(T)typeof(Quick36Game).GetField(field,flags).GetValue(game);
            T WorldValue<T>(string field)=>(T)typeof(GP.Play01.QuickWorld).GetField(field,flags).GetValue(game.World);
            var die=WorldValue<Transform>("die");
            var proof=new FeedbackProof{frame=Time.frameCount,raw=game.Match.RawDice,steps=game.Match.Steps,
                burstStyle=WorldValue<int>("burstStyle"),particles=game.World.GetComponentsInChildren<MeshRenderer>().Count(r=>r.name=="Cut paper token"&&r.gameObject.activeInHierarchy),
                dieVisible=die&&die.gameObject.activeSelf,caption=GameValue<string>("stageResult"),cashChanges=GameValue<int[]>("cashChanges"),
                audio=new[]{"music","sound","ambience"}.Select(field=>{var source=GameValue<AudioSource>(field);return new FeedbackAudio{
                    name=field,clip=source.clip?.name,playing=source.isPlaying,muted=source.mute,volume=source.volume,time=source.time,length=source.clip?source.clip.length:0};}).ToArray()};
            File.WriteAllText(Path.Combine(folder,name+"-effect.json"),JsonUtility.ToJson(proof,true));
        }
        [Serializable] sealed class ArtMaterial{
            public string name,shader,texture;public bool supported;public Vector2 scale;public Color color;
        }
        [Serializable] sealed class ArtMesh{
            public string name,indexFormat;public int instances,vertices,triangles;
        }
        [Serializable] sealed class ArtProof{
            public int frame;public ArtMaterial[] materials;public ArtMesh[] models;public string[] defaults;
        }
        void CaptureArt(string name){
            var renderers=game.World.GetComponentsInChildren<Renderer>();
            var materials=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct().ToArray();
            var proof=new ArtProof{frame=Time.frameCount,
                materials=materials.Select(m=>new ArtMaterial{name=m.name,shader=m.shader.name,supported=m.shader.isSupported,
                    texture=m.HasProperty("_LeafWash")?m.GetTexture("_LeafWash")?.name:m.HasProperty("_BaseMap")?m.GetTexture("_BaseMap")?.name:null,
                    scale=m.HasProperty("_BaseMap")?m.GetTextureScale("_BaseMap"):Vector2.one,
                    color=m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):Color.white}).ToArray(),
                defaults=materials.Where(m=>m.name=="Default-Material"||m.shader.name=="Hidden/InternalErrorShader").Select(m=>m.name).ToArray(),
                models=game.World.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh!=null&&(GP.Play01.PaperCraftModels.Names.Contains(f.gameObject.name)||f.gameObject.name=="Gensokyo valley and enclosing ridgelines"))
                    .GroupBy(f=>f.sharedMesh).Select(g=>new ArtMesh{name=g.Key.name,indexFormat=g.Key.indexFormat.ToString(),instances=g.Count(),vertices=g.Key.vertexCount,triangles=g.Key.triangles.Length/3}).ToArray()};
            File.WriteAllText(Path.Combine(folder,name+"-materials.json"),JsonUtility.ToJson(proof,true));
        }
        [Serializable] sealed class BoardMark{
            public string name,text;public Vector3 world,screen;public Rect bounds;public bool overflow;
        }
        [Serializable] sealed class BoardProof{
            public string phase;public bool overview;public int seat;public Rect camera;
            public string[] ids,estates;public int[] owners,levels,nodes;public BoardMark[] marks;
            public float ortho;public Vector3 position,rotation;
            public SightProof[] ahead,subjects;
        }
        [Serializable] sealed class SightProof{
            public string id;public Vector3 pixel;public string[] blockers;
        }
        void CaptureBoard(string name){
            var view=game.World.ViewCamera;var match=game.Match;
            var marks=FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t=>(t.name.StartsWith("Shop badge ",StringComparison.Ordinal)&&!t.name.EndsWith(" tether",StringComparison.Ordinal))||t.name.StartsWith("Seat badge ",StringComparison.Ordinal)||t.name.EndsWith(" destination",StringComparison.Ordinal))
                .Select(t=>{
                    var caption=t.GetComponentInChildren<TMPro.TextMeshPro>();caption.ForceMeshUpdate();
                    var corners=new Vector3[4];caption.rectTransform.GetWorldCorners(corners);
                    var pixels=corners.Select(view.WorldToScreenPoint).ToArray();
                    return new BoardMark{name=t.name,text=caption.text,world=t.position,screen=view.WorldToScreenPoint(t.position),
                        bounds=Rect.MinMaxRect(pixels.Min(p=>p.x),pixels.Min(p=>p.y),pixels.Max(p=>p.x),pixels.Max(p=>p.y)),overflow=caption.isTextOverflowing};
                }).ToArray();
            var proof=new BoardProof{phase=match.Phase,overview=game.World.IsOverview,seat=match.ActiveSeat,camera=view.pixelRect,
                ids=match.Board.Select(n=>n.Id).ToArray(),owners=match.Owners,levels=match.Levels,nodes=match.Seats.Select(s=>s.Node).ToArray(),marks=marks};
            proof.estates=game.World.GetComponentsInChildren<MeshFilter>()
                .Where(f=>f.name.StartsWith("Property estate ")&&f.GetComponent<Renderer>().enabled)
                .Select(f=>f.name+" / "+f.sharedMesh.name).ToArray();
            // Read the actual rendered scene, without inserting state or changing renderer visibility.
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var scenery=(System.Collections.Generic.List<Renderer>)typeof(GP.Play01.QuickWorld).GetField("scenery",flags).GetValue(game.World);
            var points=(Vector3[])typeof(GP.Play01.QuickWorld).GetField("nodes",flags).GetValue(game.World);
            var actors=(SpriteRenderer[])typeof(GP.Play01.QuickWorld).GetField("actors",flags).GetValue(game.World);
            // QA-only independent physics query; colliders stay disabled during normal simulation.
            foreach(var renderer in scenery){
                if(!sightColliders.TryGetValue(renderer,out var collider)){
                    collider=renderer.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                    sightColliders.Add(renderer,collider);
                }
                collider.enabled=renderer.enabled;
            }
            Physics.SyncTransforms();
            SightProof Sight(string id,Vector3 point){
                var pixel=view.WorldToScreenPoint(point);var ray=view.ScreenPointToRay(pixel);
                float depth=Vector3.Dot(point-ray.origin,view.transform.forward);
                return new SightProof{id=id,pixel=pixel,blockers=scenery.Where(r=>r.enabled&&sightColliders[r].Raycast(ray,out _,depth-.35f)).Select(r=>r.name).ToArray()};
            }
            int next=match.Seats[match.DecisionSeat].Node;
            proof.ahead=Enumerable.Range(0,6).Select(_=>{next=match.Board[next].Next;return Sight(match.Board[next].Id,points[next]+Vector3.up*.65f);}).ToArray();
            proof.subjects=Enumerable.Range(0,4).Where(i=>!match.Eliminated(i)).Select(i=>Sight(((char)('A'+i)).ToString(),actors[i].bounds.center)).ToArray();
            proof.ortho=view.orthographicSize;proof.position=view.transform.position;proof.rotation=view.transform.eulerAngles;
            foreach(var collider in sightColliders.Values)collider.enabled=false;
            File.WriteAllText(Path.Combine(folder,name+"-board.json"),JsonUtility.ToJson(proof,true));
        }
    }
}
#endif
