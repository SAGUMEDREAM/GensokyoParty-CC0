// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Play01;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GensokyoParty.Quick36
{
    public sealed partial class Quick36Game : MonoBehaviour
    {
        public Play01Art Art { get; set; }
        public QuickMatch Match { get; private set; }
        public static Action OnExit;
        public bool Finished => Match != null && Match.Finished;
        public bool Overview { get; private set; } = true;
        public string Stage => Match == null ? "setup" : Moving || awaitingArrival ? "moving" : Match.Phase;
        public int Turn => Match?.Turn ?? 0;
        public bool Hotseat => humans.All(value=>value);
        public bool HumanTurn => Match!=null && humans[Match.DecisionSeat];
        public bool Fast { get => fast; set { fast = value; if(world)world.Fast=value; } }
        public QuickWorld World => world;

        static readonly string[] Heroes = {"reimu","sakuya","youmu","yukari"};
        static readonly string[] Names = {"博丽灵梦","十六夜咲夜","魂魄妖梦","八云紫"};
        static readonly string[] Skills = {"梦想封印","时间停止","二刀流","隙间"};
        static readonly string[] Ability = {"取消一次负面事件","原始骰点增加或减少 1","减免 40% 通行费","指定主路前方 1 至 4 格"};
        static readonly int[] ArtIds = {0,2,5,7};
        static readonly Color Cream = new Color32(255,242,212,255), Ink = new Color32(48,43,54,255),
            Gold = new Color32(255,211,132,255), Plum = new Color32(127,50,66,255);
        readonly int[] picks = {0,1,2,3};
        readonly Dictionary<string,Sprite> skins = new Dictionary<string,Sprite>();
        readonly Queue<int> journey = new Queue<int>();
        QuickWorld world;
        Canvas canvas;
        RectTransform frame, sheet;
        AudioSource music, sound;
        TMP_Text timer, movementCaption;
        GameObject toastPanel;
        bool choosingSpark;
        Material paperCut;
        // One carved character per meaning; the seal replaces the old gilt medallions.
        static readonly string[] Marks={"币","灵","名","图","风","许","护","花","巫","时","剑","隙","闻","异","商","处"};
        int newsIcon=12;
        RectTransform winnerArt;
        static int CardIcon(string card) => card==QuickMatch.Wind?4:card==QuickMatch.License?5:card==QuickMatch.Charm?6:7;
        float nextBeat, nextAi, diceUntil;
        long setupDeadline;
        bool fast, muted, hand, scoreDetails;
        float previousFogStart,previousFogEnd;
        int targetPage, movingSeat, lastDie, seenRound;
        string toast = "";
        float toastUntil, eventUntil;
        readonly int[] cashChanges=new int[4];
        readonly float[] cashUntil=new float[4];
        readonly TMP_Text[] cashLabels=new TMP_Text[4];
        string localNews="";
        GameObject newsPanel;
        bool Moving => journey.Count != 0 || Time.unscaledTime < nextBeat || Time.unscaledTime < diceUntil;
        long Now => stageMode ? StageNow : WallNow;
        bool Human => HumanTurn;

        void Start()
        {
            previousFogStart=RenderSettings.fogStartDistance;previousFogEnd=RenderSettings.fogEndDistance;
            CreateWorld();
            var host = new GameObject("Quick36 screen",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            host.transform.SetParent(transform,false);
            canvas=host.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=250;
            frame=new GameObject("Stage",typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(host.transform,false);frame.anchorMin=frame.anchorMax=frame.pivot=new Vector2(.5f,.5f);frame.sizeDelta=new Vector2(1600,900);
            paperCut=new Material(Resources.Load<Shader>("Paper11/PaperCut"));
            Resize();
            if(!EventSystem.current){
                var es=new GameObject("Quick36 input",typeof(EventSystem),typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform,false);
            }
            music=gameObject.AddComponent<AudioSource>(); sound=gameObject.AddComponent<AudioSource>();
            music.clip=Resources.Load<AudioClip>("Paper11/market-promenade");music.loop=true;music.volume=.27f;music.Play();sound.volume=.44f;
            ambience=gameObject.AddComponent<AudioSource>();ambience.loop=true;ambience.volume=.32f;
            stream=Resources.Load<AudioClip>("Paper11/ravine-stream");canopy=Resources.Load<AudioClip>("Paper11/bamboo-canopy");
            finale=Resources.Load<AudioClip>("Paper11/festival-ribbon");
            Restart();
#if GP_STAGE
            if(!Environment.GetCommandLineArgs().Any(a=>a.EndsWith("-proof",StringComparison.Ordinal)||a=="-gp-play01-smoke"))OpenStage();
#endif
        }
        bool grandTour;
        int inspectedRegion=-1;
        static readonly string[] districts={"博丽神社","人间之里","魔法森林","雾之湖","妖怪之山","山麓圣域","迷途竹林","寺院河畔"};
        static readonly Vector3[] districtPoints={new Vector3(-52,1,-28),new Vector3(7,1,-34),new Vector3(27,1,-26),new Vector3(69,1,11),new Vector3(43,1,27),new Vector3(1,1,44),new Vector3(-31,1,26),new Vector3(-38,1,13)};
        readonly RectTransform[] districtLabels=new RectTransform[8];
        void LateUpdate()
        {
            if(stageMode&&stageControls&&stageControls.gameObject.activeInHierarchy)DockStageControls();
            if(atlasOpen || !grandTour || !Overview || Match==null || !world)return;
            for(int i=0;i<8;i++){
                var label=districtLabels[i];
                if(!label)continue;
                bool visible=mapWorld==0 && inspectedRegion<0 && (!world.RegionalView || world.ViewCamera.orthographicSize>=42);
                label.gameObject.SetActive(visible);
                if(!visible)continue;
                var pos=world.ViewCamera.WorldToScreenPoint(districtPoints[i]+Vector3.up*3);
                label.anchoredPosition=new Vector2((pos.x-Screen.width*.5f)/canvas.scaleFactor+730,(pos.y-Screen.height*.5f)/canvas.scaleFactor-452);
            }
        }
        QuickNode[] BoardNodes => grandTour ? GrandTourBoard.Nodes : QuickBoard.Nodes;
        void SelectMap(bool tour)
        {
            if (grandTour!=tour)
            {
                grandTour=tour;
                world.gameObject.SetActive(false);
                Destroy(world.gameObject);
                CreateWorld();
            }
            roundLimit=tour?12:5;
            SelectPage(MenuPage.Seats);
        }
        public void StartTourProof(int seed,int rounds)
        {
            SelectMap(true); roundLimit=rounds; StartMatch(true,seed);
        }
        void CreateWorld()
        {
            var nodes = BoardNodes;
            int[] junctions = Enumerable.Range(0,nodes.Length).Where(i=>nodes[i].Shortcut>=0).ToArray();
            world = new GameObject("Quick36 landscape").AddComponent<QuickWorld>();
            world.transform.SetParent(transform,false);
            world.Initialize(Art,nodes.Select(n=>new Vector3(n.X,0,n.Z)).ToArray(), nodes.Select(n=>n.Id).ToArray(),
                nodes.Select(n=>n.Kind=="fame"?"investigation":n.Kind).ToArray(),junctions,junctions.Select(i=>nodes[i].Shortcut).ToArray(), grandTour);
            world.Fast=fast;
            world.ReducedMotion=PlayerPrefs.GetInt("GP.ReducedMotion",0)!=0;
        }
        void Resize()
        {
            canvas.scaleFactor=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            if(!world)return;
            bool board=stageMode&&Match!=null&&(!Finished||Moving||awaitingArrival);
            float scale=canvas.scaleFactor,ox=(Screen.width-1600*scale)*.5f,oy=(Screen.height-900*scale)*.5f;
            world.ViewCamera.rect=board?new Rect(ox/Screen.width,
                (oy+(900-StageBoardY-StageBoardHeight)*scale)/Screen.height,
                1600*scale/Screen.width,StageBoardHeight*scale/Screen.height):new Rect(0,0,1,1);
        }
        void OnDestroy(){StopStageNetwork();DisposeStageCamera();RenderSettings.fogStartDistance=previousFogStart;RenderSettings.fogEndDistance=previousFogEnd;if(paperCut)Destroy(paperCut);foreach(var sprite in skins.Values)if(sprite)Destroy(sprite);}
        void Play(string name){if(!muted && sound && Array.IndexOf(Art.AudioIds,name)>=0)sound.PlayOneShot(Art.Sound(name));}
        int displayedSeconds=-1;
        void Update()
        {
            if(!canvas)return;
            Resize();
            if(stageMode){StageTick();UpdateStageFeedback();if(room.Paused)return;}
            if(winnerArt)winnerArt.localRotation=Quaternion.Euler(0,0,3*Mathf.Sin(Time.unscaledTime*3.6f));
            for(int i=0;i<4;i++){
                if(cashLabels[i]&&Time.unscaledTime>=cashUntil[i])cashLabels[i].gameObject.SetActive(false);
            }
            var key=Keyboard.current;
            if(newsPanel && newsPanel.activeSelf && Time.unscaledTime>=eventUntil)newsPanel.SetActive(false);
            if(toastPanel && toastPanel.activeSelf && Time.unscaledTime>=toastUntil)toastPanel.SetActive(false);
            if(atlasOpen && key!=null && key.escapeKey.wasPressedThisFrame){atlasOpen=false;Render();}
            if(Match==null){
                if(timer)timer.text="自动开始  "+Mathf.Max(0,Mathf.CeilToInt((setupDeadline-Now)/1000f))+" 秒";
                if(!stageMode && menuPage==MenuPage.Seats && Now>=setupDeadline)BeginConfigured();
                return;
            }
            if(!atlasOpen && !Finished && key!=null){
                if(key.mKey.wasPressedThisFrame)SetOverview(!Overview);
                if(key.fKey.wasPressedThisFrame)SetOverview(false);
            }
            if(!Finished && (Overview || atlasOpen) && Human && Now>=Match.DeadlineMs-7500)SetOverview(false);
            if(!Finished && Now>=Match.DeadlineMs-(stageMode&&Match.Phase=="response"?0:2000)){
                int timedTurn=Match.Turn,timedSeat=Match.ActiveSeat,timedFrom=Match.Seats[timedSeat].Node;string timedPhase=Match.Phase;
                int timedDecision=Match.DecisionSeat;var timedCash=stageMode?Match.Seats.Select(s=>s.Cash).ToArray():null;
                long timedRevision=Match.Revision;
                Snap();Match.Timeout(Now);
                if(stageMode&&Match.Revision!=timedRevision){
                    room.Changed();portrait.Record(Match,timedPhase=="roll"?"timeout-roll":"timeout",timedTurn,timedSeat,timedFrom,beforeCash:timedCash,decisionSeat:timedDecision,beforePhase:timedPhase);
                    for(int i=0;i<4;i++){int delta=Match.Seats[i].Cash-timedCash[i];if(delta!=0){cashChanges[i]=delta;cashUntil[i]=Time.unscaledTime+2.5f;}}
                    StageActionFeedback(timedPhase=="roll"?"roll":"timeout",timedPhase,timedSeat,timedDecision,timedCash);
                    if(timedPhase=="roll")world.ShowDice(Match.RawDice);
                }
                toast=Match.Message;toastUntil=Time.unscaledTime+4;Snap();Present();return;
            }
            if(timer && !Finished){
                int seconds=Mathf.Max(0,Mathf.CeilToInt((Match.DeadlineMs-Now-(stageMode&&Match.Phase=="response"?0:2000))/1000f));
                if(seconds!=displayedSeconds){
                    displayedSeconds=seconds;timer.text=stageMode?Clock(seconds):seconds+" 秒";
                    timer.color=stageMode?seconds<=5?FestivalPrint.Red:FestivalPrint.Sumi:seconds<=5?new Color32(255,154,126,255):Gold;
                }
            }
            if(Time.unscaledTime<diceUntil || Time.unscaledTime<nextBeat)return;
            if(journey.Count>0){
                world.SetPawn(movingSeat,journey.Dequeue(),true);Play("move");
                if(movementCaption)movementCaption.text="移动中   ·   剩余 "+(journey.Count+Match.Remaining)+" 步";
                nextBeat=Time.unscaledTime+(fast?.11f:.32f);return;
            }
            if(awaitingArrival){awaitingArrival=false;Present();return;}
            if(Finished)return;
            if(!Human && Time.unscaledTime>=nextAi)AutoAct();
            if((!stageMode||stageLocal) && !atlasOpen && Human && Match.Phase=="roll" && !hand && key!=null && key.spaceKey.wasPressedThisFrame)Submit("roll");
        }
        bool awaitingArrival;
        public void SetOverview(bool enabled)
        {
            atlasOpen=false;inspectedRegion=-1;mapWorld=Match==null?0:WorldIndex(Match.Seats[Match.ActiveSeat].Node);Overview=enabled;world.SetOverview(enabled);
            if(!enabled && Match!=null&&!Finished)world.SetFocus(Moving?movingSeat:stageMode?Match.DecisionSeat:Match.ActiveSeat,Match.Phase!="roll",stageMode&&Match.Phase=="response"?Match.ActiveSeat:-1);
            Render();
        }
        public void Restart()
        {
            if(stageMode){room=new StageRoom();pauseOffset=0;ResetStageFeedback();if(stageAddress.Length>0)SaveSeatCodes();}
            atlasOpen=false;inspectedRegion=-1;Match=null;menuPage=MenuPage.Title;hand=false;scoreDetails=false;targetPage=0;seenRound=0;
            ambience.Stop();music.volume=.27f;
            setupDeadline=Now+45000;journey.Clear();diceUntil=nextBeat=0;awaitingArrival=false;
            localNews="";world.SetIncident(false);world.SetOverview(true);Overview=true;choosingSpark=false;
            for(int i=0;i<4;i++){world.SetPawn(i,0,false);world.SetEliminated(i,false);}
            for(int i=0;i<BoardNodes.Length;i++)world.SetOwnership(i,-1,0);
            Render();
        }
        public void StartMatch(bool fourPlayers,int seed)
        {
            for(int i=0;i<4;i++)humans[i]=fourPlayers||i==0;
            BeginConfigured(seed);
        }
        void BeginConfigured() => BeginConfigured(ProofSeed??Environment.TickCount);
        void BeginConfigured(int seed)
        {
            if(stageMode){if(Match!=null)Restart();BeginStage(seed);return;}
            atlasOpen=false;Array.Clear(cashUntil,0,4);victoryPlayed=false;music.volume=.27f;localNews="";hand=false;scoreDetails=false;targetPage=0;seenRound=0;
            Match=new QuickMatch(seed,picks.Select(i=>Heroes[i]).ToArray(),Now,roundLimit,true,grandTour);
            world.SetCharacters(picks.Select(i=>ArtIds[i]).ToArray());world.SetShortcuts(Match.ShortcutOpen);
            choosingSpark=false;Snap();world.SetOverview(false);Overview=false;toast="";Present();
        }
        void SaveAndLeave()
        {
            PlayerPrefs.SetString(SaveSlot,Match.SaveGrandTour(Now));
            int mask=0;
            for(int i=0;i<4;i++)if(humans[i])mask|=1<<i;
            PlayerPrefs.SetInt(SeatsSlot,mask);
            PlayerPrefs.Save();
            Restart();
        }
        internal const string ProofSave="grand-tour-qa-save", ProofSeats="grand-tour-qa-seats";
        string SaveSlot => AtlasProof ? ProofSave : "grand-tour-save-v1";
        string SeatsSlot => AtlasProof ? ProofSeats : "grand-tour-seats-v1";

        void ResumeTour()
        {
            QuickMatch restored;
            try { restored=QuickMatch.LoadGrandTour(PlayerPrefs.GetString(SaveSlot),Now); }
            catch(FormatException){Text(sheet,"此存档无法读取",737,775,340,42,22,Cream,true);return;}
            SelectMap(true); roundLimit=restored.RoundLimit;
            Match=restored;
            for(int i=0;i<4;i++){
                humans[i]=(PlayerPrefs.GetInt(SeatsSlot,15)&(1<<i))!=0;
                picks[i]=Array.IndexOf(Heroes,Match.Seats[i].Character);
            }
            world.SetCharacters(picks.Select(i=>ArtIds[i]).ToArray());
            Snap(); Overview=false;world.SetOverview(false);Present();
        }
        void Snap()
        {
            journey.Clear();nextBeat=diceUntil=0;awaitingArrival=false;
            if(Match!=null)for(int i=0;i<4;i++){world.SetPawn(i,Match.Seats[i].Node,false);if(stageMode&&Match.Eliminated(i))HideStagePawn(i);}
        }
        public bool AutoAct()
        {
            if(Match==null || Finished || Moving || awaitingArrival)return false;
            return Submit(Match.AiChoice());
        }
        public bool Submit(string id)
        {
            if(Match==null||Finished||Moving||awaitingArrival)return false;
            int previous=Match.ActiveSeat,previousDecision=Match.DecisionSeat,previousTurn=Match.Turn,previousNode=Match.Seats[Match.ActiveSeat].Node;string phase=Match.Phase;
            int tollCount=Match.TollPayments;
            var balances=Match.Seats.Select(s=>s.Cash).ToArray();
            if(!Match.Act(id,Now))return false;
            if(stageMode){portrait.Record(Match,id,previousTurn,previous,previousNode,beforeCash:balances,decisionSeat:previousDecision,beforePhase:phase);room.Changed();localNews=Match.Message;eventUntil=Time.unscaledTime+6;}
            for(int i=0;i<4;i++){
                int delta=Match.Seats[i].Cash-balances[i];
                if(delta==0)continue;
                cashChanges[i]=delta;cashUntil[i]=Time.unscaledTime+2.5f;
            }
            bool travel=id=="enter" || id=="return";
            if(travel){
                int to=Match.Seats[previous].Node;
                world.SetPawn(previous,to,false);
                world.SetOverview(false);Overview=false;
                world.SetFocus(previous,true);
                world.Pulse("travel",previous,to);
                nextBeat=Time.unscaledTime+(fast?.28f:.82f);travelCaptionUntil=nextBeat;travelCaption=Names[picks[previous]]+" 抵达 "+Match.Board[to].Name;
            }
            // An answer to a demand belongs to the seat being dunned; StageActionFeedback shows it there.
            bool skill=phase!="response"&&(id=="youmu"||id=="reimu"||id=="plus"||id=="minus"||id.StartsWith("gap:"));
            bool card=id=="wind"||id=="reroll"||id=="license"||id=="charm"||id.StartsWith("spark:");
            bool investment=id.StartsWith("invest:");
            newsIcon=skill?8+picks[previous]:card?(id=="wind"||id=="reroll"?4:id=="license"?5:id=="charm"?6:7):investment?14:12;
            if(travel||skill||card||investment||Match.TollPayments>tollCount||!string.IsNullOrEmpty(Match.LastEvent)){localNews=Names[picks[previous]]+"   ·   "+Match.Message;eventUntil=Time.unscaledTime+5f;}
            hand=false;targetPage=0;choosingSpark=false;movingSeat=previous;
            if(!travel)foreach(int n in Match.Path)journey.Enqueue(n);
            bool rolled=id=="roll"||id=="reroll";lastDie=rolled||phase=="dice"||phase=="route"?Match.RawDice:0;
            if(rolled && Match.RawDice>0){
                lastDie=Match.RawDice;world.ShowDice(lastDie);
                diceUntil=Time.unscaledTime+(fast?.12f:.64f);
            }
            Play(rolled?"roll":phase=="response"&&id!="pay"?"skill":id.StartsWith("demand:",StringComparison.Ordinal)?"event":travel?"event":skill?"skill":card?"event":id=="upgrade"||investment?"upgrade":id=="buy"||id=="license"?"purchase":phase=="rent"?"rent":"click");
            if(skill||card)world.Pulse(skill?Heroes[picks[previous]]:"card",previous);
            else if(investment)world.Pulse("upgrade",previous,int.Parse(id.Substring(7)));
            else if(!travel && (id=="buy"||id=="upgrade"||phase=="rent"||!string.IsNullOrEmpty(Match.LastEvent)))
                world.Pulse(phase=="rent"?"rent":id,previous,Match.Seats[previous].Node);
            if(stageMode)StageActionFeedback(id,phase,previous,previousDecision,balances);
            toast=Match.Message;toastUntil=Time.unscaledTime+3.8f;
            if(Moving){awaitingArrival=true;Render();}else Present();
            return true;
        }
        void Present()
        {
            if(Match==null)return;
            if(grandTour)RecordAtlas();
            if(Finished&&!victoryPlayed){
                victoryPlayed=true;ambience.Stop();music.volume=.065f;
                if(!muted)sound.PlayOneShot(finale);
            }
            if(!Finished)UpdateAmbience();
            world.SetIncident(Match.Mist);
            if(stageMode)StageMilestoneFeedback();
            if(grandTour)world.SetTourWeather(Match.IncidentActive ? Match.IncidentName : "");world.SetShortcuts(Match.ShortcutOpen);
            if(stageMode)for(int i=0;i<4;i++)if(Match.Eliminated(i))HideStagePawn(i);
            for(int i=0;i<Match.Owners.Length;i++)world.SetOwnership(i,Match.Owners[i],Match.Levels[i]);
            if(!Finished && (stageMode||!Overview))world.SetFocus(stageMode?Match.DecisionSeat:Match.ActiveSeat,Match.Phase!="roll"&&Match.Phase!="dice",stageMode&&Match.Phase=="response"?Match.ActiveSeat:-1);
            if(Match.Mist&&seenRound!=2 && !Finished){
                toast="红雾异变降临   ·   红魔馆租金 +25%";toastUntil=Time.unscaledTime+3;
            }
            choosingSpark=false;seenRound=Match.Round;nextAi=Time.unscaledTime+(fast?.14f:.68f);Render();
        }
        RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        Image Paper(Transform p,string skin,float x,float y,float w,float h)
        {
            skin=skin=="Ivory"?"StageCard":skin=="Indigo"?"StageInk":skin=="Crimson"?"StagePrimary":skin;
            var img=Box(p,skin,x,y,w,h).gameObject.AddComponent<Image>();
            img.sprite=Skin(skin);img.type=Image.Type.Tiled;return img;
        }
        Sprite Skin(string skin)
        {
            if(!skins.TryGetValue(skin,out var sprite))skins.Add(skin,sprite=FestivalPrint.Slice(skin));
            return sprite;
        }
        // Unframed pigment laid straight onto the sheet; the fibre keeps large areas from reading as screen colour.
        RectTransform Wash(Transform p,string id,float x,float y,float w,float h,Color color)
        {
            var r=Box(p,id,x,y,w,h);var image=r.gameObject.AddComponent<Image>();
            image.sprite=Skin("StageFibre");image.type=Image.Type.Tiled;image.color=color;image.raycastTarget=false;return r;
        }
        RectTransform Mark(Transform p,string mark,float x,float y,float size,Color? tone=null)
        {
            var seal=Pic(p,Skin("StageSeal"),x,y,size,size);seal.GetComponent<Image>().color=tone??FestivalPrint.Red;
            var glyph=Text(seal,mark,-4,-1,size+8,size,20,Cream,true,true);
            glyph.font=mark.Length==1&&mark[0]<128?FestivalPrint.Serif(Art.Font):FestivalPrint.Brush(Art.Font);
            glyph.enableAutoSizing=false;glyph.fontSize=size*.80f;glyph.textWrappingMode=TextWrappingModes.NoWrap;return seal;
        }
        TMP_Text Text(Transform p,string value,float x,float y,float w,float h,int size,Color c,bool bold=false,bool center=false)
        {
            var t=Box(p,"Caption",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            // Headings are set in carved serif; small copy stays sans so it reads across a hall.
            bool heading=size>=24||bold&&size>=20;
            t.font=heading?FestivalPrint.Serif(Art.Font):Art.Font;
            t.text=value;t.fontSize=size;t.color=StageTextColor(c);t.raycastTarget=false;
            t.fontStyle=bold&&!heading?FontStyles.Bold:FontStyles.Normal;t.alignment=center?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;
            t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=Mathf.Max(stageMode?16:12,size*.7f);return t;
        }
        RectTransform Pic(Transform p,Sprite sprite,float x,float y,float w,float h)
        {
            // Fit and centre here: the rects hang from their top-left pivot, which would push art to the left.
            float fit=sprite?Mathf.Min(w/sprite.rect.width,h/sprite.rect.height):0;
            if(fit>0){float fw=sprite.rect.width*fit,fh=sprite.rect.height*fit;x+=(w-fw)*.5f;y+=(h-fh)*.5f;w=fw;h=fh;}
            var im=Box(p,"Illustration",x,y,w,h).gameObject.AddComponent<Image>();im.sprite=sprite;im.raycastTarget=false;return im.rectTransform;
        }
        RectTransform CutOut(Transform p,Sprite sprite,float x,float y,float w,float h)
        {
            var figure=Pic(p,sprite,x,y,w,h);figure.GetComponent<Image>().material=paperCut;return figure;
        }
        void Button(Transform p,string label,float x,float y,float w,float h,Action click,bool primary=false,int size=21,int icon=-1)
        {
            bool light=stageMode&&!primary;
            var panel=Paper(p,primary?"StagePrimary":light?"StageSecondary":"StageInk",x,y,w,h);
            var b=panel.gameObject.AddComponent<Button>();b.onClick.AddListener(()=>{Play("click");click();});
            b.targetGraphic=panel;b.transition=Selectable.Transition.ColorTint;
            FestivalPrint.Style(b);
            if(icon==16)Pic(panel.transform,Art.Dice[4],72,(h-33)/2,30,30);
            else if(icon>=0)Mark(panel.transform,icon==3?"图":icon==5?"符":"主",9,(h-31)/2,28,primary?FestivalPrint.Sumi:FestivalPrint.Red);
            float inset=icon>=0?40:10;
            // The paper's own cast edge takes three units at the right and bottom.
            Text(panel.transform,label,inset,1,w-inset-12,h-5,size,light?StageInk:Cream,true,true);
        }
        void Render()
        {
            if(!frame)return;
            stageControls=null;displayedSeconds=-1;
            world.ControlsOnRight=false;
            world.SetStagePresentation(stageMode);
            world.SetShowcase(Match==null,!stageMode||!showRoom&&stageAddress.Length==0);
            world.SetStageOwnershipFlags(stageMode);
            world.ShowRoutes(Match != null && !Moving && !awaitingArrival && Match.Phase == "route"
                ? Match.Seats[Match.ActiveSeat].Node : -1, Match?.Remaining ?? 0);
            if(sheet){sheet.gameObject.SetActive(false);Destroy(sheet.gameObject);}
            winnerArt=null;sheet=Box(frame,"View",0,0,1600,900);timer=movementCaption=null;toastPanel=newsPanel=null;
            if(atlasOpen)Atlas();
            else if(Match==null){if(stageMode)StageLobby();else Menu();}
            else if(Finished&&!Moving&&!awaitingArrival)Result();
            else BoardHud();
            if(stageMode&&Match!=null)StageOverlay();
        }
        static string RegionName(string region){
            if(region.Length>0 && region[0]>127)return region;
            if(region=="misty-lake")return "雾之湖";
            if(region=="netherworld")return "冥界";
            if(region=="scarlet-mansion")return "红魔馆";
            return Play01Text.T("region."+region);
        }
        static string PhaseName(string phase)
        {
            switch(phase){
                case "gateway":return "跨界旅行";
                case "commission":return "地点委托";
                case "roll":return "准备出发";
                case "dice":return "调整骰点";
                case "route":return "岔路抉择";
                case "buy":return "取得经营权";
                case "upgrade":return "升级经营权";
                case "rent":return "通行费";
                case "response":return "追讨应答";
                case "event":return "幻想乡见闻";
                case "draw":return "选择手牌";
                default:return "巡游";
            }
        }
        void BoardHud()
        {
            if(stageMode){StageBoardHud();return;}
            int active=Moving||awaitingArrival?movingSeat:Mathf.Clamp(stageMode?Match.DecisionSeat:Match.ActiveSeat,0,3);
            var player=Match.Seats[active];
            if(Overview){
                var map=Paper(sheet,"Indigo",18,15,418,65).transform;
                Text(map,grandTour?(mapWorld!=0?WorldNames[mapWorld]:inspectedRegion>=0?districts[inspectedRegion]:"大巡游地表"):"幻想乡全图",15,8,149,48,25,Cream,true);
                Text(map,"第 "+Match.Round+" 轮   /   "+Names[picks[active]],162,8,239,48,20,Gold);
                if(grandTour)WorldIndexButtons();
                if(grandTour && mapWorld==0){
                    for(int i=0;i<8;i++){
                        int index=i;
                        var region=Paper(sheet,"Indigo",0,0,140,38).rectTransform;
                        districtLabels[i]=region;
                        bool here=BoardNodes[player.Node].Region==BoardNodes[i*6].Region;
                        Text(region,(here?"◆ ":"")+districts[i],2,0,136,38,19,here?Gold:Cream,true,true);
                        region.gameObject.AddComponent<Button>().onClick.AddListener(()=>{
                            inspectedRegion=index;
                            world.InspectRegion(districtPoints[index],12);Render();
                        });
                    }
                    if(inspectedRegion>=0)Button(sheet,"返回八区全图",20,90,220,54,()=>PreviewWorld(0),false,20);
                }
                if(grandTour && !Moving && !awaitingArrival)Button(sheet,"保存并返回主菜单",21,808,259,60,SaveAndLeave,false,21);
                var nav=Paper(sheet,"Indigo",957,806,623,70).transform;
                Text(nav,stageMode&&room.Paused?"对局已暂停 · 可查看全图":"计时继续 · 即将托管时返回棋盘",106,8,290,54,18,Cream);
                timer=Text(nav,"",19,8,95,54,23,Gold,true);
                Button(nav,"返回回合   F",408,9,194,52,()=>SetOverview(false),true,20);
                return;
            }
            for(int i=0;i<4;i++){
                var s=Match.Seats[i];int hero=picks[i];bool selected=i==active;
                var box=Paper(sheet,selected?"Crimson":"Indigo",20+267*i,16,262,81).transform;
                Pic(box,Art.Portraits[ArtIds[hero]],8,6,63,68);
                Text(box,(char)('A'+i)+"   "+Names[hero],77,8,175,30,22,Cream,true);
                Mark(box,Marks[0],74,43,24);Text(box,s.Cash.ToString(),99,40,63,32,18,Gold);
                if(Time.unscaledTime<cashUntil[i]){
                    cashLabels[i]=Text(box,(cashChanges[i]>0?"+":"")+cashChanges[i],206,41,51,28,14,Cream,true,true);
                }
                Mark(box,Marks[2],164,43,24);Text(box,s.Fame.ToString(),189,40,22,32,18,Gold);
            }
            var turn=Paper(sheet,"Indigo",1100,16,477,81).transform;
            Text(turn,"第 "+Match.Round+" / "+Match.RoundLimit+" 轮    ·    "+Names[picks[active]],17,10,346,60,24,Cream,true);
            timer=Text(turn,"",362,10,96,60,24,Gold,true,true);
            if(Match.IncidentActive){
                var band=Paper(sheet,"Crimson",20,108,505,48).transform;
                Mark(band,Marks[13],11,5,36,FestivalPrint.Sumi);
                Text(band,!Match.Mist?Match.IncidentName+"异变 · 调查 "+Match.IncidentProgress+" / 3   "+(Match.IncidentName=="永夜"?"补给点额外恢复":"调查点额外名望"):Match.MistContributions>=2?"红雾调查完成   ·   贡献者各获 50 币":"红雾异变   ·   红魔馆租金 +25%    调查 "+Match.MistContributions+" / 2",57,3,434,42,18,Cream,true);
            }
            if(!Overview && Time.unscaledTime<eventUntil && localNews.Length>0){
                var strip=Paper(sheet,"Indigo",20,Match.IncidentActive?164:108,639,59).transform;
                newsPanel=strip.gameObject;Mark(strip,Marks[newsIcon],14,8,40);Text(strip,localNews,68,4,553,49,18,Cream);
            }
            int node=player.Node;
            if(grandTour){
                Button(sheet,"幻想乡图鉴",703,809,165,60,OpenAtlas,false,20);
                if(node>=GrandTourBoard.Underground){
                    bool spring=node>=GrandTourBoard.Netherworld;
                    var resource=Paper(sheet,"Indigo",702,750,166,48).transform;
                    Text(resource,(spring?"春度   ":"地热   ")+(spring?Match.SpringPower(active):Match.Heat(active)),8,0,150,48,21,Gold,true,true);
                }
            }
            var ledger=Paper(sheet,"Indigo",20,782,671,96).transform;
            string area=RegionName(BoardNodes[node].Region),place=BoardNodes[node].Name;
            Text(ledger,area==place?place:area+"   /   "+place,20,10,369,41,27,Cream,true);
            Mark(ledger,Marks[1],19,52,27);Text(ledger,player.Power+" / 5",50,50,72,32,19,Gold);
            Text(ledger,"总资产 "+Match.Score(active)+"   欠款 "+player.Debt,130,50,264,32,19,Gold);
            if(!stageMode||stageSolo)Button(ledger,"符卡  "+(stageSolo?Match.Seats[0]:player).Hand.Count,405,18,120,59,()=>{hand=!hand;targetPage=0;Render();},hand,18);
            else Text(ledger,"私牌请看手机",402,18,126,59,17,Cream,false,true);
            Button(ledger,Overview?"跟随 F":"全图 M",529,18,120,59,()=>SetOverview(!Overview),false,18);
            if(Moving||awaitingArrival){
                var roll=Paper(sheet,"Indigo",1070,783,506,94).transform;
                if(lastDie>0)Pic(roll,Art.Dice[lastDie-1],16,14,63,63);
                movementCaption=Text(roll,travelCaptionUntil>Time.unscaledTime?travelCaption:Time.unscaledTime<diceUntil?"原骰 "+lastDie+"   ·   "+(Match.Phase=="dice"?Match.Stage?"等待调整":"等待时停":Match.Stage?Match.Steps+" 步":(Match.Steps-2)+" + 2 = "+Match.Steps+" 步"):"移动中   ·   剩余 "+(journey.Count+Match.Remaining)+" 步",90,12,405,69,24,Cream,true);
                return;
            }
            if(hand&&(!stageMode||stageSolo)){
                var h=Paper(sheet,"Ivory",25,461,621,308).transform;
                Text(h,"手持符卡",22,10,450,43,26,Ink,true);
                int row=0;
                foreach(string card in (stageSolo?Match.Seats[0]:player).Hand){
                    Mark(h,Marks[CardIcon(card)],22,68+row*71,48);
                    Text(h,card,82,65+row*71,122,61,21,Plum,true);
                    Text(h,QuickMatch.CardText(card,Match.Stage),215,65+row*71,382,61,18,Ink);row++;
                }
                if(row==0)Text(h,"暂无符卡",24,72,440,52,21,Ink);
            }
            var legal=Match.Options;
            bool spark=legal.Any(o=>o.Id.StartsWith("spark:"));
            var opts=legal.Where(o=>o.Id.StartsWith("spark:")==choosingSpark).ToList();
            bool showActions=Human&&(!stageMode||stageLocal);
            bool simple=Match.Phase=="roll" && opts.Count==1 && !spark;
            int count=showActions?Math.Min(4,Math.Max(0,opts.Count-targetPage*4)):0;
            int height=130+count*52+(showActions&&opts.Count>4?50:0)+(showActions&&spark?50:0);
            if(simple)height=153;
            var actions=Paper(sheet,"Ivory",1100,877-height,477,height).transform;
            Text(actions,showActions?PhaseName(Match.Phase):Human?"请在手机选择":"电脑行动中",20,9,430,39,27,Ink,true);
            string hint=Match.Phase=="roll"?Names[picks[active]]+"   ·   "+Skills[picks[active]]+"   ·   "+(picks[active]==3?3:2)+" P":Match.Message;
            if(Match.Phase=="roll"){
                int cooldown=Math.Max(0,player.ReadyRound-Match.Round);
                hint=Skills[picks[active]]+" · "+(picks[active]==3?3:2)+"P   "+(cooldown>0?"冷却 "+cooldown+" 回合":Ability[picks[active]]);
            }
            if(choosingSpark)hint="极限火花   ·   选择本轮停收租金的地块";
            var tile=BoardNodes[node];
            if(Match.Phase=="buy")hint=tile.Name+"   ·   无主   ·   租金 "+Match.SiteRent(node)+" 币\n购入后现金 "+(player.Cash-tile.Price)+" 币";
            if(Match.Phase=="rent")hint=tile.Name+"   ·   "+Names[picks[Match.Owners[node]]]+"经营\nLv."+Match.Levels[node]+"   ·   落点租金 "+Match.Rent(node)+" 币";
            if(Match.Phase=="upgrade")hint=tile.Name+"   ·   自有 Lv."+Match.Levels[node]+"   ·   当前租金 "+Match.Rent(node)+" 币";
            var invest=opts.FirstOrDefault(o=>o.Id.StartsWith("invest:"));
            if(invest!=null||Match.Phase=="upgrade"){
                int shop=invest==null?node:int.Parse(invest.Id.Substring(7)),level=Match.Levels[shop];
                hint="扩建 "+BoardNodes[shop].Name+"   ·   Lv."+level+" → "+(level+1)
                    +"\n租金 "+Match.Rent(shop)+" → "+Match.RentAtLevel(shop,level+1)+"    过店费 "+Match.PassFee(shop)+" → "+QuickMatch.FeeAtLevel(level+1);
            }
            if(Match.Phase=="commission")hint=QuickMatch.CommissionTitle(tile.Id)+" · "+tile.Name;
            if(Match.Phase=="gateway")hint=(node==GrandTourBoard.NetherGateway?"冥界石阶 · 收集春度":"旧地狱 · 经营地热")+"\n旅行消耗本次行动，异界行动一轮后可返回。";
            if(Match.Phase=="route")hint=tile.Name+"   ·   剩余 "+Match.Remaining+" 步"+(grandTour && opts.Any(o=>o.Id.StartsWith("visit:"))?"\n可选沿途地点结束移动并办理访问。":"");
            if(Match.Phase=="dice")hint="原骰 "+Match.RawDice+"   ·   无调整时前进 "+(Match.RawDice+Match.DiceBonus)+" 步";
            Text(actions,hint,22,48,430,simple?30:65,simple?18:19,Plum);
            if(!hand && (Time.unscaledTime>=eventUntil || !localNews.EndsWith(toast,StringComparison.Ordinal)) && Time.unscaledTime<toastUntil && !string.IsNullOrWhiteSpace(toast)){
                var note=Paper(sheet,"Indigo",21,708,675,65).transform;
                toastPanel=note.gameObject;Text(note,toast,16,5,640,55,20,Cream);
            }
            if(!showActions)return;
            for(int i=0;i<count;i++){
                var op=opts[i+targetPage*4];string id=op.Id;
                long revision=Match.Revision; var current=Match;
                Button(actions,op.Label,18,(simple?84:112)+i*52,441,48,()=>{if(Match==current && Match.Revision==revision)Submit(id);},i==0,20);
            }
            if(opts.Count>4){
                int pages=(opts.Count+3)/4;
                Button(actions,"更多选择    "+(targetPage+1)+" / "+pages,18,114+count*52,441,45,()=>{
                    targetPage=(targetPage+1)%pages;Render();
                },false,18);
            }
            if(spark)Button(actions,choosingSpark?"返回回合行动":"极限火花   ·   选择停租地块",18,112+count*52+(opts.Count>4?50:0),441,48,()=>{choosingSpark=!choosingSpark;targetPage=0;Render();},false,20);

        }
        void Result()
        {
            var p=Paper(sheet,"Ivory",123,140,1354,630).transform;
            Text(p,stageMode?"舞台对抗 · 胜负已定":"幻想乡宴会",37,18,926,67,46,Ink,true);
            Text(p,stageMode?"比总资产；同分先比名望，再比现金 · 破产者按出局先后":Match.RoundLimit+" 轮巡游结束    /    总资产排名",40,90,885,37,22,Plum);
            int col=0;
            foreach(int i in Enumerable.Range(0,4).OrderBy(i=>Match.Rank(i))){
                int rank=Match.Rank(i),hero=picks[i];var s=Match.Seats[i];
                int lift=rank==1?0:rank==2?17:rank==3?30:40;
                var c=Paper(p,rank==1?"Crimson":"Indigo",33+col*323,138+lift,310,302).transform;
                var riser=Paper(p,rank==1?"Crimson":"Indigo",36+col*323,440+lift,304,62-lift).transform;
                if(rank==1)Text(riser,"优 胜",8,2,288,54,28,Gold,true,true);
                Text(c,"第 "+rank+" 名",14,8,282,37,24,Gold,true,true);
                var portrait=CutOut(c,Art.Chibis[ArtIds[hero]],66,41,178,126);
                if(rank==1)winnerArt=portrait;
                Text(c,Names[hero],13,165,284,43,27,Cream,true,true);
                Text(c,stageMode&&Match.Eliminated(i)?"第"+(Match.EliminatedTurn(i)/4+1)+"轮破产":Match.Score(i)+" 分",13,205,284,43,32,Gold,true,true);
                if(scoreDetails){
                    int propertyValue=Match.Score(i)-s.Cash-s.Fame*50+s.Debt;
                    Text(c,"现金 "+s.Cash+"   ·   地产 "+propertyValue,12,244,286,23,18,Cream,false,true);
                    Text(c,"名望 "+s.Fame+" × 50   ·   债务 "+s.Debt,12,267,286,23,17,Cream,false,true);
                }else Text(c,"现金 "+s.Cash+" 币   ·   名望 "+s.Fame,12,246,286,40,20,Cream,false,true);
                col++;
            }
            Button(p,scoreDetails?"收起分项":"查看分项",37,513,222,70,()=>{scoreDetails=!scoreDetails;Render();});
            if(grandTour)Button(p,"幻想乡图鉴",274,513,218,70,OpenAtlas);
            Button(p,"返回主菜单",513,513,231,70,Restart);
            Button(p,"经典 24 节点",772,513,231,70,()=>OnExit?.Invoke());
            Button(p,"再来一局",1021,508,294,80,()=>BeginConfigured(),true,27);
        }
    }
}
