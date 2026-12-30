// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using System.Text;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
#endif
using GP.Session;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GensokyoParty.Quick36
{
    public sealed partial class Quick36Game
    {
        void HideStagePawn(int i)=>world.SetEliminated(i,true);
        bool stageMode,stageLocal,stageSolo,stageTools,stageGuide,guidePaused;
        StageRoom room;
        StagePortraitFeed portrait=new StagePortraitFeed();
        long pauseAt,pauseOffset;
        float stageVolume=1,stageResultUntil;
        string stageResult="";
        int stageContributions,stageFeedbackSeat;
        int stageCashPendingSeat=-1;
        readonly int[] stagePendingCash=new int[4];
        bool stageMistSeen;
        TMPro.TMP_Text stageResultText;
        readonly TMPro.TMP_Text[] stageAssetText=new TMPro.TMP_Text[4];
        void ResetStageFeedback(){stageGuide=false;guidePaused=false;stageResult="";stageResultUntil=0;stageContributions=0;stageFeedbackSeat=0;stageCashPendingSeat=-1;stageMistSeen=false;victoryPlayed=false;Array.Clear(cashUntil,0,4);ResetStageNotices();}
        void StageResult(string text){stageResult=text;stageResultUntil=Time.unscaledTime+3;}
        string StageDetail()=>Time.unscaledTime<stageResultUntil?stageResult:Match.Mist?
            "红雾调查 "+Match.MistContributions+" / 2 · "+(Match.MistContributions>=2?"调查完成":"红魔馆租金 +25%"):
            StageMarketText.Length>0?StageMarketText:Match.Rehearsal?"定向演练":stageSolo?"十二轮 · 一人试玩":"十二轮 · 舞台对抗";
        string StageMarketText=>QuickMatch.StageRentTrend(Match.Round).Length==0?"":QuickMatch.StageRentTrend(Match.Round)+" · 末位每回合多领 "+QuickMatch.StageRelief+" 币";
        string StageAssets(int i)=>Time.unscaledTime<cashUntil[i]?(cashChanges[i]>0?"+":"−")+Mathf.Abs(cashChanges[i])+"币 · 资产 "+Match.Score(i):
            "资产 "+Match.Score(i)+" · 灵力 "+Match.Seats[i].Power;
        string StageDecisionHint(System.Collections.Generic.IReadOnlyList<QuickOption> options)
        {
            int seat=Match.DecisionSeat,node=Match.Seats[seat].Node;
            if(Match.Phase=="buy")return "落点租 "+Match.SiteRent(node)+" · 路费 "+QuickMatch.FeeAtLevel(1)+"币\n现金用于付款，购地也计入总资产";
            if(Match.Phase=="upgrade"||Match.Phase=="roll"&&options.Any(o=>o.Id.StartsWith("invest:",StringComparison.Ordinal))){
                var option=options.FirstOrDefault(o=>o.Id.StartsWith("invest:",StringComparison.Ordinal));
                int shop=Match.Phase=="upgrade"?node:int.Parse(option.Id.Substring(7));
                return "租 "+Match.Rent(shop)+" → "+Match.RentAtLevel(shop,Match.Levels[shop]+1)+" · 路费 "+Match.PassFee(shop)+" → "+QuickMatch.FeeAtLevel(Match.Levels[shop]+1)+"币\n扩建支出全额计入资产，留现金防追讨";
            }
            if(Match.Phase=="rent"||Match.Phase=="response"){
                int due=Match.Phase=="response"?60:Match.Rent(node);var bill=Match.PreviewStageBill(seat,due);
                return "原额 "+due+"币 · 支付后余 "+bill.after+"币\n"+(bill.shortfall>0?"不足 "+bill.shortfall+"币将破产；可用减免自救":bill.sales.Length>0?"需变卖 "+bill.sales.Length+"处房产，仅回收原地价一半":"可用减免减少支出，保留经营现金");
            }
            return "";
        }
        void UpdateStageFeedback(){
            music.volume=(victoryPlayed?.065f:.27f)*stageVolume;sound.volume=.44f*stageVolume;ambience.volume=.32f*stageVolume;
            if(Match==null||Finished)return;
            AdvanceStageNotice();
            if(stageResultText&&stageResultUntil>0&&Time.unscaledTime>=stageResultUntil){
                stageResultUntil=0;stageResultText.text=StageDetail();
            }
            for(int i=0;i<4;i++){
                if(!stageAssetText[i]||cashUntil[i]<=0)continue;
                if(Time.unscaledTime>=cashUntil[i]){
                    cashUntil[i]=0;stageAssetText[i].text=StageAssets(i);
                }
                if(stageMoney[i]&&!Match.Eliminated(i)){
                    float t=Mathf.Clamp01((cashUntil[i]-Time.unscaledTime-2.08f)/.42f);
                    int amount=Match.Seats[i].Cash-Mathf.RoundToInt(cashChanges[i]*t*t*t);
                    if(amount!=shownCash[i]){shownCash[i]=amount;stageMoney[i].text=StageCash(amount);}
                }
            }
        }
        void StageActionFeedback(string id,string phase,int actor,int decider,int[] before){
            stageFeedbackSeat=actor;
            if(!string.IsNullOrEmpty(Match.LastEvent))QueueStageEvent(actor);
            if(StageBusy){
                for(int i=0;i<4;i++)stagePendingCash[i]=Match.Seats[i].Cash-before[i];
                if(stagePendingCash.Any(delta=>delta!=0))stageCashPendingSeat=actor;
            }
            string seat=((char)('A'+actor)).ToString();
            if(id.StartsWith("demand:",StringComparison.Ordinal)){
                int responder=Match.DecisionSeat;world.Challenge(actor,responder);
                StageResult(seat+" → "+(char)('A'+responder)+" · 追讨60币");
            }else if(phase=="response"){
                int paid=Match.Seats[actor].Cash-before[actor];
                if(id=="reimu"){world.Pulse("reimu",decider);StageResult((char)('A'+decider)+"梦想封印 · 免付追讨");}
                else if(id=="barrier"||id=="spirit"){world.Pulse("barrier",decider);StageResult((char)('A'+decider)+(id=="barrier"?"折半结界":"灵力抵挡")+" · 60→30币"+(paid==30?"":" · 实付"+paid));}
                else StageResult((char)('A'+decider)+" → "+seat+" · 支付"+paid+"币");
            }else if(id=="buy"||id=="license"||id=="upgrade"||id.StartsWith("invest:",StringComparison.Ordinal)){
                int node=id.StartsWith("invest:",StringComparison.Ordinal)?int.Parse(id.Substring(7)):Match.Seats[actor].Node;
                int spent=before[actor]-Match.Seats[actor].Cash;
                StageResult(seat+(id=="license"?"许可购入 · ":id=="buy"?"购入 · ":"扩建 · ")+Match.Board[node].Name+" −"+spent+"币");
            }else if(id=="roll"||phase=="dice")StageResult(seat+(id=="reroll"?"疾风重掷 · ":"原骰")+Match.RawDice+(Match.Phase=="dice"?" · 等待调整":(id=="plus"?" · 时停+1":id=="minus"?" · 时停−1":"")+" · "+Match.Steps+"步"));
        }
        void StageMilestoneFeedback(){
            if(Finished){stageCashPendingSeat=-1;return;}
            if(stageCashPendingSeat>=0){
                int seat=stageCashPendingSeat,delta=stagePendingCash[seat];stageCashPendingSeat=-1;
                for(int i=0;i<4;i++)if(stagePendingCash[i]!=0){cashChanges[i]=stagePendingCash[i];cashUntil[i]=Time.unscaledTime+2.5f;}
                if(delta!=0){StageResult((char)('A'+seat)+"抵达结算 · 现金 "+(delta>0?"+":"−")+Mathf.Abs(delta)+"币");world.Pulse(delta<0?"rent":"event",seat);Play(delta<0?"rent":"event");}
            }
            if(Match.Mist&&!stageMistSeen){stageMistSeen=true;QueueStageMist(false);world.Pulse("mist",stageFeedbackSeat);Play("event");StageResult("红雾异变 · 红魔馆租金 +25%");}
            QueueStageMilestones();
            if(Match.MistContributions!=stageContributions){stageContributions=Match.MistContributions;if(stageContributions==2)QueueStageMist(true);world.Pulse("mist",stageFeedbackSeat);Play("event");StageResult("红雾调查 +1 · "+stageContributions+" / 2"+(stageContributions>=2?" · 租金恢复":""));}
        }
        public string StageError=>stageError;
        string stageAddress="",stageError="",stageIp="127.0.0.1";
        int stagePort;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        HttpListener stageListener;
        System.Diagnostics.Process gateway;
        readonly ConcurrentQueue<HttpListenerContext> stageRequests=new ConcurrentQueue<HttpListenerContext>();
#endif
        string stageKey="";
        static long WallNow=>(long)(Time.realtimeSinceStartupAsDouble*1000);
        long StageNow=>(room!=null&&room.Paused?pauseAt:WallNow)-pauseOffset;
        public StageRoom StageRoom=>room;
        public string StageAddress=>stageAddress;
        public bool StageBusy=>Moving||awaitingArrival;
        public void OpenStage()
        {
            if(Match!=null)return;
            if(grandTour){grandTour=false;Destroy(world.gameObject);CreateWorld();}
            stageMode=true;stageSolo=false;roundLimit=12;room=new StageRoom();pauseOffset=0;
            Application.runInBackground=true;
            var ip=StageIps().FirstOrDefault(x=>x!="127.0.0.1");if(ip!=null)stageIp=ip;
            Render();
        }
        static string[] StageIps()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
            .OrderBy(n=>n.Description.IndexOf("virtual",StringComparison.OrdinalIgnoreCase)>=0||n.Description.IndexOf("vpn",StringComparison.OrdinalIgnoreCase)>=0||n.Description.IndexOf("zerotier",StringComparison.OrdinalIgnoreCase)>=0||n.Description.IndexOf("tailscale",StringComparison.OrdinalIgnoreCase)>=0?2:n.NetworkInterfaceType==NetworkInterfaceType.Ethernet?0:1).SelectMany(n=>n.GetIPProperties().UnicastAddresses)
            .Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&!a.Address.ToString().StartsWith("169.254.",StringComparison.Ordinal))
            .Select(a=>a.Address.ToString()).Concat(new[]{"127.0.0.1"}).Distinct().ToArray();
#else
            return new[]{"127.0.0.1"};
#endif
        }
        void SaveSeatCodes()
        {
            string file=Path.Combine(Application.persistentDataPath,"stage-seat-codes.txt");
            File.WriteAllText(file,"仅工作人员私下分发。新局或重新绑定后旧码/凭证失效。\n"+stageAddress+"\n"+string.Join("\n",Enumerable.Range(0,4).Select(i=>(char)(65+i)+" 席："+room.Code(i))),Encoding.UTF8);
        }
        public void StartStageNetwork()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            StopStageNetwork();
            try {
                stageKey=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
                var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int internalPort=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
                stageListener=new HttpListener();stageListener.Prefixes.Add("http://127.0.0.1:"+internalPort+"/");stageListener.Start();
                var listener=stageListener;
                Task.Run(async()=>{while(listener.IsListening){try{var c=await listener.GetContextAsync();if(c.Request.Headers["X-Stage-Key"]!=stageKey){c.Response.StatusCode=403;c.Response.Close();continue;}stageRequests.Enqueue(c);}catch(HttpListenerException){break;}catch(ObjectDisposedException){break;}}});
                for(stagePort=8181;stagePort<8191;stagePort++){
                    // The gateway binds both addresses; a free LAN port alone is insufficient.
                    var lan=new TcpListener(IPAddress.Parse(stageIp),stagePort);
                    var local=new TcpListener(IPAddress.Loopback,stagePort);
                    try{
                        lan.Start();
                        if(stageIp!="127.0.0.1")local.Start();
                        break;
                    }catch(SocketException){}finally{local.Stop();lan.Stop();}
                }
                if(stagePort==8191)throw new IOException("8181–8190端口占用，请结束旧舞台服务");
                string folder=Application.isEditor?Path.GetFullPath("output/stage-gateway"):Path.Combine(Application.dataPath,"..","StageGateway");
                var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(folder,"StageGateway.exe"),"--urls http://"+stageIp+":"+stagePort+(stageIp=="127.0.0.1"?"":";http://127.0.0.1:"+stagePort)){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,RedirectStandardError=true};
                info.EnvironmentVariables["GP_STAGE_UPSTREAM"]="http://127.0.0.1:"+internalPort;
                info.EnvironmentVariables["GP_STAGE_KEY"]=stageKey;info.EnvironmentVariables["GP_STAGE_PARENT"]=System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
                gateway=System.Diagnostics.Process.Start(info);
                string errorFile=Path.Combine(Application.persistentDataPath,"stage-gateway-errors.txt");
                gateway.ErrorDataReceived+=(sender,e)=>{if(e.Data!=null)File.AppendAllText(errorFile,e.Data+"\n");};gateway.BeginErrorReadLine();
                stageAddress="http://"+stageIp+":"+stagePort+"/web/";stageError="";SaveSeatCodes();
            }catch(Exception e){stageError="服务启动失败："+e.Message;StopStageNetwork();}
            Render();
#endif
        }
        void StopStageNetwork()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            stageListener?.Close();stageListener=null;
            if(gateway!=null){try{if(!gateway.HasExited)gateway.Kill();}catch(InvalidOperationException){}gateway.Dispose();gateway=null;}
            while(stageRequests.TryDequeue(out var c))c.Response.Abort();
#endif
            stageAddress="";
        }
        void StageTick()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            long before=room.Version;
            int count=0;
            while(count++<16&&stageRequests.TryDequeue(out var c)){
                try{
                    StageView view;
                    string path=c.Request.Url.AbsolutePath;
                    bool web=path.StartsWith("/web/",StringComparison.Ordinal);
                    bool full=web||path.StartsWith("/portrait/",StringComparison.Ordinal);
                    if(full)path=path.Substring(web?"/web".Length:"/portrait".Length);
                    if(path=="/board.jpg"){
                        byte[] frameBytes=StageBoardFrame();c.Response.ContentType="image/jpeg";c.Response.ContentLength64=frameBytes.Length;
                        c.Response.OutputStream.Write(frameBytes,0,frameBytes.Length);c.Response.Close();continue;
                    }
                    if(path=="/public")view=room.PublicView(Now,StageBusy);
                    else if(path=="/me"){
                        string auth=c.Request.Headers["Authorization"]??"";
                        view=room.View(auth.StartsWith("Bearer ",StringComparison.Ordinal)?auth.Substring(7):"",Now,StageBusy);
                    }else{
                        using(var reader=new StreamReader(c.Request.InputStream,Encoding.UTF8)){
                            string json=reader.ReadToEnd();if(json.Length>8192)throw new ArgumentException("Request too large");
                            var cmd=JsonUtility.FromJson<StageCommand>(json);
                            string incompatible=web?StageWebContract.Validate(cmd,room.PublicView(Now)):"";
                            view=incompatible.Length>0?new StageView{error=incompatible}:path=="/claim"?room.Claim(cmd.code??"",Now):path=="/action"?room.Action(cmd,Now,Submit,StageBusy):new StageView{error="Unknown endpoint"};
                        }
                    }
                    byte[] bytes=Encoding.UTF8.GetBytes(full?JsonUtility.ToJson(portrait.Snapshot(view,Match,Now)):JsonUtility.ToJson(view));c.Response.ContentType="application/json; charset=utf-8";c.Response.ContentLength64=bytes.Length;c.Response.OutputStream.Write(bytes,0,bytes.Length);c.Response.Close();
                }catch(Exception e){
                    c.Response.Abort();
                    if(!(e is HttpListenerException)&&!(e is IOException)&&!(e is ObjectDisposedException))Debug.LogException(e);
                }
            }
            if(before!=room.Version&&Match==null)Render();
            if(gateway!=null&&gateway.HasExited&&stageError.Length==0){stageError="手机网关已退出；主机仍可接管，按大厅重新开放";Render();}
#endif
            var k=Keyboard.current;
            if(k==null)return;
            if(k.pKey.wasPressedThisFrame)StageHost("pause");
            if(k.enterKey.wasPressedThisFrame&&Match==null)BeginStage();
            if(k.f7Key.wasPressedThisFrame)StageHost("reconnect");
            if(k.f8Key.wasPressedThisFrame)StageHost("finish-round");
            if(k.f9Key.wasPressedThisFrame)StageHost("ai");
            if(k.f10Key.wasPressedThisFrame)StageHost("local");
            if(k.f6Key.wasPressedThisFrame)StageHost("rebind");
        }
        // Host-only entry shared by physical keys and the explicitly enabled internal Player proof.
        public void StageHost(string command)
        {
            if(command=="pause"){
                if(!room.Paused){pauseAt=WallNow;room.SetPaused(true);}else{pauseOffset+=WallNow-pauseAt;room.SetPaused(false);}
            }
            else if(command=="reconnect"){StartStageNetwork();return;}
            else if(command=="finish-round"&&Match!=null){Match.FinishAfterRound();room.Changed();}
            else if(command=="ai"&&Match!=null){int who=Match.DecisionSeat;humans[who]=!humans[who];}
            else if(command=="local")stageLocal=!stageLocal;
            else if(command=="volume"){stageVolume=((Mathf.RoundToInt(stageVolume*4)+1)%5)/4f;muted=stageVolume==0;music.mute=sound.mute=ambience.mute=muted;UpdateStageFeedback();}
            else if(command=="rebind"&&Match!=null){room.Rebind(Match.DecisionSeat);SaveSeatCodes();}
            Render();
        }
        public void BeginStage(int seed=0)
        {
            if(!stageMode||Match!=null)return;
            portrait=new StagePortraitFeed();ResetStageFeedback();
            room.Start(seed==0?Environment.TickCount:seed,Now);Match=room.Match;
            for(int i=0;i<4;i++){picks[i]=Array.IndexOf(Heroes,Match.Seats[i].Character);humans[i]=!stageSolo||i==0;world.SetEliminated(i,false);}
            world.SetCharacters(picks.Select(i=>ArtIds[i]).ToArray());Snap();Overview=false;world.SetOverview(false);Present();
        }
        public void BeginStageScenario(string scenario)
        {
            if(!stageMode)return;
            portrait=new StagePortraitFeed();ResetStageFeedback();
            Match=QuickMatch.CreateStageRehearsal(scenario,Now);room.Attach(Match);
            for(int i=0;i<4;i++){picks[i]=Array.IndexOf(Heroes,Match.Seats[i].Character);humans[i]=true;world.SetEliminated(i,false);}
            world.SetCharacters(picks.Select(i=>ArtIds[i]).ToArray());Snap();Overview=false;world.SetOverview(false);Present();
        }
        void StagePortrait(Transform parent,int hero,float x,float y,float width,float height)
        {
            var source=Art.Portraits[ArtIds[hero]];
            var r=source.rect;
            float h=r.height*.32f,w=Mathf.Min(r.width,h*width/height);
            var face=Box(parent,"Portrait",x,y,width,height).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            face.texture=source.texture;
            face.uvRect=new Rect((r.center.x-w*.5f)/source.texture.width,(r.yMax-h)/source.texture.height,
                w/source.texture.width,h/source.texture.height);
            face.raycastTarget=false;face.material=paperCut;
        }
        bool showRoom;
        void StageLobby()
        {
            if(!showRoom&&stageAddress.Length==0){
                TitleSlip(64,54,false);
                var objective=Paper(sheet,"StageInk",1068,236,452,82).transform;
                Text(objective,"掷骰选路 · 买店经营\n十二轮后，比的是总资产",16,8,416,62,20,Cream,false,true);
                Button(sheet,"单人巡游",1068,332,452,104,BeginStageSolo,true,40);
                Button(sheet,"好友同游",1068,450,452,84,()=>{showRoom=true;Render();},false,32);
                Button(sheet,"其他玩法",1068,548,452,72,LeaveFestival,false,27);
                Button(sheet,"经营攻防演练",1068,650,220,58,()=>BeginStageScenario("economy"),false,20);
                Button(sheet,"岔路演练",1300,650,220,58,()=>BeginStageScenario("route"),false,20);
                Button(sheet,"玩法说明",1068,720,452,58,OpenStageGuide,false,24);
                if(stageGuide)DrawStageGuide();
                return;
            }
            TitleSlip(64,54,true);
            var p=Paper(sheet,"StageSilk",887,171,670,560).transform;
            var online=Box(p,"Friends",12,24,640,245);
            Text(online,"好友同游",24,14,590,48,32,Cream,true);
            Text(online,stageAddress.Length>0?stageAddress:"选择本机网卡，开放同一舞台房间。",24,72,590,50,24,Gold,true);
            if(stageAddress.Length==0){int row=0;foreach(var ip in StageIps().Take(4)){
                string selected=ip;Button(online,ip,24+(row%2)*296,127+(row/2)*47,284,43,()=>{stageIp=selected;Render();},stageIp==ip,18);row++;
            }}else Text(online,"各席输入私发席位码，选角并准备。",24,132,590,60,23,Cream);
            for(int i=0;i<4;i++){
                int hero=Array.IndexOf(Heroes,room.Character(i));
                CutOut(sheet,Art.Portraits[ArtIds[hero]],22+i*201,374,238,337);
                var seat=Paper(sheet,"StageInk",46+i*201,711,190,98).transform;
                Wash(seat,"Seat colour",3,3,182,8,StageSeatColors[i]);
                Text(seat,(char)(65+i)+" · "+Names[hero],6,13,178,32,21,Cream,true,true);
                Text(seat,room.IsReady(i)?"已准备":room.PublicView(Now).seats[i].claimed?"已入场":"等待入场",6,49,178,30,18,Gold,false,true);
            }
            if(stageAddress.Length==0)Button(p,"开放手机房间",36,270,286,64,StartStageNetwork,false,25);
            else Button(p,"查看私发席位码",36,270,286,64,()=>Application.OpenURL("file:///"+Path.Combine(Application.persistentDataPath,"stage-seat-codes.txt").Replace('\\','/')),false,24);
            Button(p,"四人开场",340,270,294,64,()=>{stageSolo=false;stageLocal=false;BeginStage();},true,26);
            Text(p,stageError.Length>0?stageError:"十二轮 · 每人起手三张符卡",38,352,594,66,21,Cream);
            Button(p,stageAddress.Length>0?"关闭房间并返回":"返回",36,449,284,60,()=>{StopStageNetwork();showRoom=false;OpenStage();},false,21);
            Button(p,"单人巡游",340,449,294,60,BeginStageSolo,false,21);
        }
        void LeaveFestival(){StopStageNetwork();stageMode=false;room=null;roundLimit=5;Render();}
        public void BeginStageSolo(){stageSolo=true;stageLocal=true;BeginStage();Render();}
        // Shared 1600x900 layout; the camera uses the same board bounds at every resolution.
        const float StageMargin=16,StageBoardY=130,StageBoardHeight=900-StageBoardY;
        readonly TMPro.TMP_Text[] stageMoney=new TMPro.TMP_Text[4];
        readonly int[] shownCash=new int[4];
        RectTransform Band(Transform parent,string id,float x,float y,float w,float h,Color color)
        {
            var r=Box(parent,id,x,y,w,h);
            var image=r.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color=color;image.raycastTarget=false;return r;
        }
        static readonly Color StageInk=FestivalPrint.Sumi,StageMuted=new Color32(88,68,64,255);
        static readonly Color[] StageSeatColors={new Color32(180,67,57,255),new Color32(66,111,157,255),new Color32(57,131,105,255),new Color32(133,94,158,255)};
        static Color StageTextColor(Color color)=>color==Ink?StageInk:color==Plum?StageMuted:color==Cream?new Color32(252,244,226,255):color==Gold?FestivalPrint.Gold:color;
        string StageSeat(int seat)=>(char)('A'+seat)+" · "+Names[picks[seat]];
        string StageClock()=>Clock(Mathf.Max(0,Mathf.CeilToInt((Match.DeadlineMs-Now-(Match.Phase=="response"?0:2000))/1000f)));
        static string Clock(int seconds)=>seconds+"<size=42%> 秒</size>";
        static string StageCash(int amount)=>amount+"<size=52%> 币</size>";
        RectTransform stageControls;
        void DockStageControls()
        {
            // At most one move per decision. Do not pull a button out from under a press.
            if(world.ControlsOnRight||Mouse.current?.leftButton.isPressed==true)return;
            var viewport=world.ViewCamera.pixelRect;
            float scale=canvas.scaleFactor;
            float controlsWidth=stageControls.rect.width;
            var left=new Rect(viewport.xMin+24*scale,viewport.yMin+24*scale,controlsWidth*scale,stageControls.rect.height*scale);
            int covered=world.CoveredSeats(left);
            if(covered==0)return;
            var right=left;right.x=viewport.xMax-(controlsWidth+24)*scale;
            if(world.CoveredSeats(right)>=covered)return;
            world.ControlsOnRight=true;
            stageControls.anchoredPosition=new Vector2(1600-24-controlsWidth,stageControls.anchoredPosition.y);
        }
        void StageBoardHud()
        {
            int active=Moving||awaitingArrival?movingSeat:Mathf.Clamp(Match.DecisionSeat,0,3);
            var player=Match.Seats[active];int node=player.Node;var tile=BoardNodes[node];
            // The header is the margin of a printed map: bare washi, a thick and a thin rule, one block of seat pigment.
            Wash(sheet,"Header sheet",0,0,1600,StageBoardY,FestivalPrint.Washi);
            Band(sheet,"Thick rule",0,StageBoardY-9,1600,4,FestivalPrint.Sumi);
            Band(sheet,"Thin rule",0,StageBoardY-2,1600,2,FestivalPrint.Sumi);
            Box(sheet,"StageBoard",0,StageBoardY,1600,StageBoardHeight);
            const float seatWidth=270,seatHeight=StageBoardY-9;
            var seats=Box(sheet,"StageSeats",0,0,seatWidth*4,seatHeight);
            for(int i=0;i<4;i++){
                var s=Match.Seats[i];bool selected=i==active,gone=Match.Eliminated(i);int hero=picks[i];
                var card=Box(seats,"StageSeat"+i,seatWidth*i,0,seatWidth,seatHeight);
                if(selected)Wash(card,"Acting pigment",0,0,seatWidth,seatHeight,StageSeatColors[i]);
                else if(i>0&&i-1!=active)Band(card,"Seat divider",0,16,1.5f,seatHeight-32,new Color(FestivalPrint.Sumi.r,FestivalPrint.Sumi.g,FestivalPrint.Sumi.b,.4f));
                StagePortrait(card,hero,12,7,94,seatHeight-7);
                Mark(card,((char)('A'+i)).ToString(),10,9,27,selected?FestivalPrint.Sumi:StageSeatColors[i]);
                Text(card,Names[hero],114,9,152,29,21,selected?Cream:StageInk,true);
                shownCash[i]=s.Cash;
                stageMoney[i]=Text(card,gone?"已破产":StageCash(s.Cash),114,36,150,48,gone?27:38,selected?Cream:gone?Plum:StageInk,true);
                stageAssetText[i]=Text(card,StageAssets(i),114,85,152,26,17,selected?Cream:Plum);
            }
            var status=Box(sheet,"StageStatus",seatWidth*4,0,1600-seatWidth*4,seatHeight);
            Band(status,"Status rule",0,0,4,seatHeight,FestivalPrint.Sumi);
            Band(status,"Status hairline",8,0,1.5f,seatHeight,FestivalPrint.Sumi);
            Text(status,"第 "+Match.Round+" 轮",26,8,160,42,30,Ink,true);
            // One notch per round, so the length of the match is visible without reading.
            float notch=Mathf.Min(16,186f/Match.RoundLimit);
            for(int i=0;i<Match.RoundLimit;i++)
                Wash(status,"Round "+(i+1),182+i*notch,i+1==Match.Round?16:20,notch-4,i+1==Match.Round?26:18,
                    i+1<Match.Round?FestivalPrint.Sumi:i+1==Match.Round?FestivalPrint.Red:new Color32(206,193,164,255));
            timer=Text(status,StageClock(),382,2,128,62,48,Ink,true,true);
            string phase=Match.Phase=="response"?(char)('A'+Match.ActiveSeat)+" → "+(char)('A'+Match.DecisionSeat)+" · 追讨60币 · 应答":
                Moving||awaitingArrival||Match.Phase=="dice"?StageSeat(active)+" · "+(Match.Phase=="dice"?"调整骰点":"行进中"):
                StageSeat(active)+" · "+PhaseName(Match.Phase);
            Text(status,(room.Paused?"暂停 · ":"")+phase,26,54,476,32,22,Ink,true);
            stageResultText=Text(status,StageDetail(),26,87,476,26,18,Plum);

            var location=Paper(sheet,"StageCard",16,142,300,47).transform;
            Mark(location,Overview?"图":"处",9,8,28);
            Text(location,tile.Name,46,1,240,42,22,Ink,true);
            if(stageSolo)Button(sheet,"符卡  "+Match.Seats[0].Hand.Count,1100,142,154,47,()=>{hand=!hand;Render();},hand,20,5);
            else Text(Paper(sheet,"StageCard",1100,142,154,47).transform,"私牌请看手机",4,1,142,42,18,Ink,true,true);
            Button(sheet,Overview?"跟随 F":"全图 M",1264,142,154,47,()=>SetOverview(!Overview),false,20,3);
            Button(sheet,stageTools?"收起主持":"主持 / 暂停",1428,142,156,47,()=>{stageTools=!stageTools;Render();},stageTools,18,12);

            DrawStageNotice();
            if(hand&&stageSolo){
                int held=Match.Seats[0].Hand.Count;
                var h=Paper(sheet,"StageCard",966,200,618,72+Mathf.Max(1,held)*70).transform;
                Text(h,"我的符卡",22,10,450,43,27,Ink,true);
                int row=0;
                foreach(string card in Match.Seats[0].Hand){
                    float y=60+row*70;
                    Band(h,"Card rule",20,y-3,574,1.5f,new Color32(190,174,146,255));
                    Mark(h,CardMark(card),22,y+7,48,StageCardTone(card));
                    Text(h,card,84,y,126,62,22,Ink,true);
                    Text(h,QuickMatch.CardText(card,true),216,y,378,62,18,Plum);row++;
                }
                if(row==0)Text(h,"暂无符卡",24,60,440,52,21,Plum);
            }
            if(Moving||awaitingArrival||!Human)return;
            if(!stageLocal){
                var phone=Paper(sheet,"StageCard",24,804,292,74).transform;phone.name="StageControls";
                stageControls=(RectTransform)phone;
                Mark(phone,((char)('A'+active)).ToString(),13,13,42,StageSeatColors[active]);
                Text(phone,"请 "+(char)('A'+active)+" 席看手机",68,6,212,32,21,Ink,true);
                Text(phone,PhaseName(Match.Phase),68,37,212,26,18,Plum);
                return;
            }
            var legal=Match.Options;bool spark=legal.Any(o=>o.Id.StartsWith("spark:"));
            var opts=legal.Where(o=>o.Id.StartsWith("spark:")==choosingSpark).ToList();
            if(Match.Phase=="roll")opts=opts.OrderBy(o=>o.Id=="roll"?0:1).ToList();
            const int perPage=3;
            int pages=Math.Max(1,(opts.Count+perPage-1)/perPage);targetPage%=pages;
            int count=Math.Min(perPage,opts.Count-targetPage*perPage);
            float rowHeight=Match.Phase=="route"?104:count==3?54:Match.Phase=="upgrade"||Match.Phase=="roll"?66:58;
            string decisionHint=StageDecisionHint(opts);
            float hintHeight=decisionHint.Length>0?58:0;
            float height=48+hintHeight+count*(rowHeight+8)+(pages>1||spark?48:0);
            var controls=Paper(sheet,"StageCard",24,876-height,366,height+4).transform;controls.name="StageControls";
            stageControls=(RectTransform)controls;
            Wash(controls,"Acting seat",3,3,357,34,StageSeatColors[active]);
            Text(controls,StageSeat(active)+" · "+tile.Name,14,3,338,33,20,Cream,true);
            if(hintHeight>0)Text(controls,decisionHint,16,39,332,53,17,Ink);
            for(int i=0;i<count;i++){
                var op=opts[i+targetPage*perPage];string id=op.Id;long revision=Match.Revision;var current=Match;
                string label=id.StartsWith("demand:")?"追讨 "+StageSeat(int.Parse(id.Substring(7)))+" · 60币":Match.Phase=="buy"&&id=="pass"?"保留现金":op.Label;
                if(id=="main"||id=="short")label=label.Split('（')[0];
                if(id=="upgrade"||id.StartsWith("invest:"))label=label.Split('；')[0];
                Button(controls,label,13,42+hintHeight+i*(rowHeight+8),332,rowHeight,()=>{if(Match==current&&Match.Revision==revision)Submit(id);},i==0,id=="roll"?25:20,id=="roll"?16:-1);
            }
            float footer=height-50;
            if(pages>1)Button(controls,"更多 "+(targetPage+1)+" / "+pages,14,footer,spark?126:332,40,()=>{targetPage=(targetPage+1)%pages;Render();},false,18);
            if(spark)Button(controls,choosingSpark?"返回行动":"极限火花 · 选地块",pages>1?148:14,footer,pages>1?198:332,40,()=>{choosingSpark=!choosingSpark;targetPage=0;Render();},false,18);
            if(room.Paused)foreach(var button in controls.GetComponentsInChildren<UnityEngine.UI.Button>())button.interactable=false;
        }
        static string CardMark(string card)=>card==QuickMatch.Wind?"风":card==QuickMatch.License?"许":card==QuickMatch.Charm?"护":
            card.StartsWith("追",StringComparison.Ordinal)?"追":card.StartsWith("折",StringComparison.Ordinal)?"界":"花";
        static Color StageCardTone(string card)=>CardMark(card) switch{
            "风"=>new Color32(63,138,126,255),"许"=>new Color32(176,122,48,255),"护"=>new Color32(62,101,144,255),
            "追"=>FestivalPrint.Red,"界"=>new Color32(109,90,147,255),_=>new Color32(196,92,60,255)};
        // The cartouche of a woodblock sheet: one tall title slip and a small publisher's slip beside it.
        void TitleSlip(float x,float y,bool across)
        {
            const string title="幻想乡巡游",side="舞台对抗";
            float step=across?104:112,length=title.Length*step+48,width=across?142:156;
            var slip=Paper(sheet,"StageCard",x,y,across?length:width,across?width:length).transform;slip.name="Title slip";
            for(int i=0;i<title.Length;i++){
                var glyph=Text(slip,title[i].ToString(),across?20+i*step:2,across?0:18+i*step,across?step:148,across?134:step,60,Ink,true,true);
                glyph.font=FestivalPrint.Brush(Art.Font);glyph.enableAutoSizing=false;glyph.fontSize=across?108:118;
            }
            var maker=Paper(sheet,"StagePrimary",across?x:x+166,across?y+152:y,across?side.Length*40+30:56,across?50:side.Length*40+30).transform;maker.name="Mode slip";
            for(int i=0;i<side.Length;i++)Text(maker,side[i].ToString(),across?11+i*40:2,across?1:11+i*40,across?40:48,across?43:40,28,Cream,true,true);
        }
        void StageOverlay()
        {
            if(stageTools&&!Finished){
                var tools=Paper(sheet,"Ivory",959,246,577,430).transform;
                Text(tools,"舞台主持",20,12,530,44,29,Ink,true);
                Button(tools,room.Paused?"继续对局 · P":"暂停 · P",20,70,258,52,()=>StageHost("pause"));
                Button(tools,"本轮后结算 · F8",298,70,258,52,()=>StageHost("finish-round"));
                Button(tools,"当前席电脑 · F9",20,138,258,52,()=>StageHost("ai"));
                Button(tools,stageLocal?"关闭本机接管":"本机接管 · F10",298,138,258,52,()=>StageHost("local"));
                Button(tools,"重开手机网关",20,206,258,52,()=>StageHost("reconnect"));
                Button(tools,"当前席换码 · F6",298,206,258,52,()=>StageHost("rebind"));
                Button(tools,stageVolume==0?"声音 关 · 点按调节":"声音 "+Mathf.RoundToInt(stageVolume*100)+"% · 点按调节",20,274,258,44,()=>StageHost("volume"),false,18);
                Button(tools,"玩法说明 · 暂停阅读",298,274,258,44,OpenStageGuide,false,18);
                Button(tools,"减少动态 · "+(world.ReducedMotion?"开":"关"),20,330,258,44,()=>{world.ReducedMotion=!world.ReducedMotion;PlayerPrefs.SetInt("GP.ReducedMotion",world.ReducedMotion?1:0);PlayerPrefs.Save();Render();},false,18);
                Text(tools,stageAddress.Length>0?stageAddress:"尚未开放手机房间",20,388,536,35,20,Plum);
            }
            if(stageError.Length>0)Text(sheet,stageError,64,627,1000,40,20,Cream,true);
            if(stageGuide)DrawStageGuide();
        }
        void OpenStageGuide()
        {
            stageGuide=true;guidePaused=Match!=null&&!room.Paused;
            if(guidePaused)StageHost("pause");else Render();
        }
        void CloseStageGuide()
        {
            bool resume=guidePaused;stageGuide=false;guidePaused=false;
            if(resume&&Match!=null&&room.Paused)StageHost("pause");else Render();
        }
        void DrawStageGuide()
        {
            var veil=Band(sheet,"Guide input veil",0,0,1600,900,new Color(.18f,.16f,.22f,.55f));
            veil.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            var page=Paper(sheet,"StageCard",245,125,1110,650).transform;page.name="StageGuide";
            Text(page,"一页学会幻想乡巡游",30,18,1050,52,34,Ink,true);
            Text(page,"目标：十二轮结束后，总资产最高的旅伴获胜。",30,77,1050,43,25,Plum,true);
            string[] titles={"01 · 掷骰，选择路线","02 · 买店，留好现金","03 · 用技能和符卡争取优势","04 · 名望与委托也能赢"};
            string[] notes={"掷出几点走几格。遇到岔路，比较落点和沿途费用，再选主路或捷径。","经过对手店铺付路费，停下另付租金。第6轮起租金×1.5，第10轮起×2.5，记得留现金。自己回合掷骰前可扩建。","追讨符可向对手要60币，末位除外。被追讨时，用折半结界或2灵力可减到30币。留意角色技能的灵力与冷却。","名望每点计50资产，调查红雾、完成委托都能追分。每回合领60币，第6轮起末位再多领60币。"};
            for(int i=0;i<4;i++){
                float x=30+i%2*535,y=140+i/2*152;
                Text(page,titles[i],x,y,500,35,25,Plum,true);
                Text(page,notes[i],x,y+41,500,100,22,Ink).alignment=TMPro.TextAlignmentOptions.TopLeft;
            }
            var score=Paper(page,"StageInk",30,462,1050,88).transform;
            Text(score,"总资产 = 现金 + 店铺地价 + 扩建支出 + 名望×50",18,6,1010,36,23,Gold,true);
            Text(score,"现金不足会自动变卖房产，仅回收原地价一半；仍不足付款才会破产。",18,43,1010,30,19,Cream);
            Button(page,Match==null?"返回主菜单":guidePaused?"继续对局":"返回对局",780,575,300,55,CloseStageGuide,true,25);
        }
    }
}
