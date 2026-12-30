// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace GP.Play01
{
    public sealed partial class StageWebClient : MonoBehaviour
    {
        public Play01Art Art;
        QuickWorld world;
        StagePortraitSnapshot snapshot;
        readonly StageWebTimeline timeline=new StageWebTimeline();
        readonly Queue<StagePresentationEvent> pending=new Queue<StagePresentationEvent>();
        readonly Dictionary<string,Sprite> surfaces=new Dictionary<string,Sprite>();
        Coroutine animation;
        Canvas canvas;
        RectTransform root,header,dock,tools;
        TMP_Text clock,notice,receipt;
        readonly TMP_Text[] names=new TMP_Text[4],cash=new TMP_Text[4],markers=new TMP_Text[4];
        readonly Image[] portraits=new Image[4];
        readonly int[] artIds={0,2,5,7};
        static readonly string[] heroes={"reimu","sakuya","youmu","yukari"},shortNames={"灵梦","咲夜","妖梦","紫"};
        static readonly Color Ink=new Color32(46,41,56,255),Paper=new Color32(250,243,226,255),Red=new Color32(180,62,46,255),Gold=new Color32(240,214,150,255),Muted=new Color32(88,68,64,255);
        AudioSource audioSource;
        string token="",message="",layoutKey="",panel="",selectedRoute="";
        bool fetching,posting,suspended,resuming=true,compatible=true,reduced,silent;
        float receivedAt,rtt,lastContact=-100,uiWidth,uiHeight,topInset,bottomInset,dockHeight,receiptUntil;
        Vector2 lastScreen;
        string Api(string endpoint)=>new Uri(new Uri(Application.absoluteURL.Length>0?Application.absoluteURL:"http://127.0.0.1:8181/web/"),"/api/web/"+endpoint).AbsoluteUri;
        StageView State=>snapshot?.state;
        bool Urgent=>State!=null&&State.phase=="response"&&State.seat==State.decisionSeat;
        bool Connected=>Time.realtimeSinceStartup-lastContact<3&&!suspended&&!resuming&&compatible;
        bool CanAct=>Connected&&!posting&&State!=null&&!State.paused&&State.actions.Length>0;

        void Start()
        {
            gameObject.name="StageWebClient";Application.targetFrameRate=30;Application.runInBackground=true;
            token=BridgeToken();reduced=PlayerPrefs.GetInt("stage-web-reduced",0)==1;
            var nodes=QuickBoard.Nodes;var branches=Enumerable.Range(0,nodes.Length).Where(i=>nodes[i].Shortcut>=0).ToArray();
            world=new GameObject("Unity Web paper world").AddComponent<QuickWorld>();world.transform.SetParent(transform,false);
            world.Initialize(Art,nodes.Select(n=>new Vector3(n.X,0,n.Z)).ToArray(),nodes.Select(n=>n.Id).ToArray(),nodes.Select(n=>n.Kind).ToArray(),branches,branches.Select(i=>nodes[i].Shortcut).ToArray());
            world.PortraitPresentation=true;world.ReducedMotion=reduced;world.SetStagePresentation(true);world.SetStageOwnershipFlags(true);world.SetOverview(false);
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.volume=.32f;
            var go=new GameObject("Mobile Unity UI",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));go.transform.SetParent(transform,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            root=Rect(go.transform,"Portrait",0,0,360,800);root.anchorMin=root.anchorMax=new Vector2(.5f,1);root.pivot=new Vector2(.5f,1);
            if(!EventSystem.current)new GameObject("Mobile input",typeof(EventSystem),typeof(InputSystemUIInputModule));
            BuildHeader();Resize();Render();BridgeReady();StartCoroutine(Poll());
        }
        IEnumerator Poll()
        {
            while(true){
                if(!suspended&&!fetching&&!posting){yield return Fetch(token.Length>0?"me":"public",null);}
                yield return new WaitForSecondsRealtime(.22f);
            }
        }
        IEnumerator Fetch(string endpoint,StageCommand command)
        {
            fetching=true;float start=Time.realtimeSinceStartup;
            using(var request=new UnityWebRequest(Api(endpoint),command==null?"GET":"POST")){
                request.downloadHandler=new DownloadHandlerBuffer();request.timeout=4;
                if(token.Length>0)request.SetRequestHeader("Authorization","Bearer "+token);
                if(command!=null){request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(command)));request.SetRequestHeader("Content-Type","application/json");}
                yield return request.SendWebRequest();
                if(request.result!=UnityWebRequest.Result.Success){message="连接中断，正在重新连接主机";layoutKey="";}
                else {
                    StagePortraitSnapshot next=null;
                    try{next=JsonUtility.FromJson<StagePortraitSnapshot>(request.downloadHandler.text);}catch(ArgumentException){message="主机回复无法读取";}
                    if(next!=null){
                        rtt=Time.realtimeSinceStartup-start;lastContact=Time.realtimeSinceStartup;
                        if(next.protocol!=StageWebContract.Protocol||next.resources!=StageWebContract.Resources||next.state.rules!=QuickMatch.StageRuleset){compatible=false;message="游戏版本已更新，请重新载入";layoutKey="";}
                        else if(!next.state.ok){
                            message=next.error.Length>0?next.error:next.state.error;
                            if(endpoint=="me"){token="";BridgeSaveToken("");resuming=true;layoutKey="";}
                        }else {
                            if(next.state.token.Length>0){token=next.state.token;BridgeSaveToken(token);next.state.token="";}
                            Receive(next,resuming);resuming=false;
                            if((command!=null&&next.state.accepted)||message=="连接中断，正在重新连接主机")message="";
                            else if(next.state.error.Length>0)message=next.state.error;
                        }
                    }
                }
            }
            fetching=false;RenderIfChanged();
        }
        void Receive(StagePortraitSnapshot next,bool resume)
        {
            var batch=timeline.Apply(next,resume);
            if(batch.ignored)return;
            bool changedRoom=snapshot!=null&&snapshot.state.sessionId!=next.state.sessionId;
            if(next.state.phase!="route"||State?.phase!="route"||State.decisionSeat!=next.state.decisionSeat||
                State.seats[State.active].node!=next.state.seats[next.state.active].node||snapshot.remaining!=next.remaining)
                selectedRoute="";
            if(changedRoom&&token.Length>0&&next.state.seat<0){token="";BridgeSaveToken("");}
            snapshot=next;receivedAt=Time.realtimeSinceStartup;
            if(batch.reset){CancelAnimation();panel="";selectedRoute="";if(Urgent)world.SetOverview(false);SyncWorld();}
            else {
                foreach(var e in batch.events)pending.Enqueue(e);
                if(animation==null&&pending.Count>0)animation=StartCoroutine(Animate());
                else if(animation==null)SyncWorld();
            }
            if(Urgent){panel="";selectedRoute="";}
            UpdateHeader();RenderIfChanged();
        }
        void SyncWorld()
        {
            if(State==null||State.seats.Length!=4)return;
            world.SetCharacters(State.seats.Select(s=>artIds[Mathf.Max(0,Array.IndexOf(heroes,s.character))]).ToArray());
            for(int i=0;i<4;i++){world.SetPawn(i,State.seats[i].node,false);world.SetEliminated(i,State.seats[i].eliminated);}
            foreach(var n in snapshot.board)world.SetOwnership(n.index,n.owner,n.level);
            world.SetIncident(snapshot.mist);
            if(snapshot.shortcuts.Length>0)world.SetShortcuts(snapshot.shortcuts);
            world.SetFocus(State.decisionSeat,State.phase!="roll",State.phase=="response"?State.active:-1);
            world.ShowRoutes(State.phase=="route"?State.seats[State.active].node:-1,snapshot.remaining);
            world.PreviewBranch(selectedRoute);
        }
        void CancelAnimation(){if(animation!=null)StopCoroutine(animation);animation=null;pending.Clear();}
        IEnumerator Animate()
        {
            yield return null;
            while(pending.Count>0){
                var e=pending.Dequeue();world.SetFocus(e.seat,false);
                if(e.action=="roll"||e.action=="timeout-roll"||e.action=="reroll"){
                    receiptText=(e.action=="reroll"?"疾风重掷 · 骰面 ":"骰面 ")+e.raw+(e.phase=="dice"?" · 等待点数调整":" → 前进 "+e.steps+" 格");
                    if(!reduced)world.ShowDice(e.raw);Sound("roll");receiptUntil=Time.unscaledTime+4;
                    if(!reduced)yield return new WaitForSecondsRealtime(pending.Count>3?.12f:.5f);
                }
                if(e.path.Length>0){
                    world.SetPawn(e.seat,e.from,false);
                    int pathIndex=0;
                    foreach(int n in e.path){
                        world.SetPawn(e.seat,n,!reduced);Sound("move");
                        string source=e.action=="plus"?"时停+1 · ":e.action=="minus"?"时停-1 · ":e.action.StartsWith("gap:",StringComparison.Ordinal)?"隙间 · ":e.action=="reroll"?"疾风重掷 · ":"";
                        pathIndex++;
                        receiptText=source+"前进 "+e.steps+" 格 · "+(pathIndex==e.path.Length?"已抵达 ":"经过 ")+QuickBoard.Nodes[n].Name;receiptUntil=Time.unscaledTime+3;
                        if(!reduced)yield return new WaitForSecondsRealtime(pending.Count>3?.09f:.20f);
                    }
                    while(!reduced&&world.IsMoving)yield return null;
                }
                if(e.action=="buy"||e.action=="license"||e.action=="upgrade"||e.action.StartsWith("invest:",StringComparison.Ordinal)){
                    int property=e.action.StartsWith("invest:",StringComparison.Ordinal)?int.Parse(e.action.Substring(7)):e.nodes.Length==4?e.nodes[e.seat]:e.from;
                    world.Pulse(e.action.StartsWith("invest:",StringComparison.Ordinal)?"upgrade":e.action,e.seat,property);Sound(e.action=="upgrade"||e.action.StartsWith("invest:",StringComparison.Ordinal)?"upgrade":"purchase");
                }else if(e.beforePhase=="response"&&e.action!="pay"){
                    if(!reduced)world.Pulse(e.action=="reimu"?"reimu":"barrier",e.decisionSeat);Sound("skill");
                    if(e.action=="reimu"){receiptText="梦想封印 · "+(char)('A'+e.decisionSeat)+" 免付追讨";receiptUntil=Time.unscaledTime+3;}
                }
                else if(e.action.StartsWith("demand:",StringComparison.Ordinal)&&!reduced)world.Challenge(e.seat,int.Parse(e.action.Substring(7)));
                if(e.nodes.Length==4)for(int i=0;i<4;i++)world.SetPawn(i,e.nodes[i],false);
                if(e.beforeCash.Length==4&&e.cash.Length==4){
                    int payer=e.beforePhase=="response"?e.decisionSeat:e.seat,delta=e.cash[payer]-e.beforeCash[payer];
                    if(delta!=0){receiptText=e.beforePhase=="response"?(e.action=="barrier"?"折半结界 · ":e.action=="spirit"?"灵力抵挡 · ":"")+(char)('A'+payer)+" → "+(char)('A'+e.seat)+" 实付 "+(-delta)+" 币":
                        (char)('A'+payer)+" · "+(delta>0?"+":"")+delta+" 币 · 现金 "+e.cash[payer];receiptUntil=Time.unscaledTime+3;}
                }
            }
            animation=null;SyncWorld();layoutKey="";Render();
        }
        string receiptText="";
        void Sound(string id){if(!silent&&audioSource&&Array.IndexOf(Art.AudioIds,id)>=0)audioSource.PlayOneShot(Art.Sound(id));}
        StageCommand Command(string action)=>new StageCommand{action=action,token=token,requestId=Guid.NewGuid().ToString("N"),version=State.version,
            decisionId=State.decisionId,sessionId=State.sessionId,protocol=StageWebContract.Protocol,resources=StageWebContract.Resources,rules=QuickMatch.StageRuleset};
        void Submit(string action)
        {
            if(!CanAct)return;
            if(Urgent||animation==null){Sound("click");panel="";posting=true;StartCoroutine(Send(Command(action),"action"));Render();}
        }
        void Claim(string code)
        {
            if(posting||State==null||code.Trim().Length==0)return;
            var command=Command("");command.code=code.Trim();posting=true;StartCoroutine(Send(command,"claim"));
        }
        IEnumerator Send(StageCommand command,string endpoint)
        {
            while(fetching)yield return null;
            if(endpoint=="action"&&(suspended||State.decisionId!=command.decisionId||State.version!=command.version||(State.started&&SecondsLeft()<=0)))message="局面已更新，请重新选择";
            else yield return Fetch(endpoint,command);
            posting=false;layoutKey="";Render();
        }
        float SecondsLeft()=>snapshot==null?0:Mathf.Max(0,(snapshot.deadline-snapshot.now)/1000f-(State.paused?0:Time.realtimeSinceStartup-receivedAt+rtt*.5f));
        void Update()
        {
            if(!canvas)return;
            if(lastScreen!=new Vector2(Screen.width,Screen.height))Resize();
            UpdateCashCounters();
            if(clock)clock.text=State==null?"连接中":State.paused?"已暂停":!State.started?"待开场":State.finished?"已结束":Mathf.CeilToInt(SecondsLeft())+" 秒";
            if(clock)clock.color=Urgent?Red:Ink;
            UpdateReceiptPresentation();
            if(Time.realtimeSinceStartup-lastContact>3&&!posting&&notice){notice.text="正在重新连接主机";if(wide&&receipt)receipt.text="";}
            if(!Connected){
                // A reconnect can return exactly the same decision and version.
                layoutKey="";
                foreach(var button in actionButtons)if(button)button.interactable=false;
            }
            UpdateProof();
        }
        void OnApplicationFocus(bool focus){if(focus&&suspended)BrowserVisibility("visible");}
        public void BrowserVisibility(string value)
        {
            suspended=value!="visible";
            if(!suspended&&canvas){resuming=true;CancelAnimation();layoutKey="";Render();}
            else foreach(var button in actionButtons)if(button)button.interactable=false;
        }
        void OnDestroy(){foreach(var sprite in surfaces.Values)if(sprite)Destroy(sprite);}
    }
}
