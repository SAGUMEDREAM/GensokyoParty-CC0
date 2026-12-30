// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using GP.Domain;
using GP.Graybox;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static GP.Play01.Play01Text;
using Image=UnityEngine.UI.Image;
using Button=UnityEngine.UI.Button;

namespace GP.Play01
{
    /// <summary>Presentation and input only. LocalMatch is the sole rules authority.</summary>
    public sealed partial class Play01Game : MonoBehaviour
    {
        [SerializeField] private TextAsset boardSource;
        [SerializeField] private TextAsset economySource;
        [SerializeField] private Play01Art art;
        [SerializeField] public bool Map02;
        private static readonly Color Ink=new Color32(41,58,64,255);
        private static readonly Color Paper=new Color32(245,246,248,255);
        private static readonly Color Accent=new Color32(66,112,148,255);
        private static readonly Color[] SeatColors={new Color32(175,72,94,255),new Color32(57,118,169,255),new Color32(58,132,108,255),new Color32(126,91,160,255)};
        // Relative placement derived from the owner's reference, not geographical coordinates.
        private static readonly Vector2[] Anchors={
            new Vector2(11,-1),new Vector2(.5f,-2),new Vector2(-1.7f,-3),new Vector2(3,0),
            new Vector2(6,3),new Vector2(8,2),new Vector2(-8,7),new Vector2(-8,4),
            new Vector2(-5.5f,5.5f),new Vector2(-3,8),new Vector2(-1,7.5f),new Vector2(1.5f,8.5f),
            new Vector2(4,8),new Vector2(4,-5),new Vector2(1.8f,-7),new Vector2(-3,-7),
            new Vector2(-9,-6),new Vector2(-8,-3.5f),new Vector2(6,7),new Vector2(8,8.5f),
            new Vector2(10.5f,7),new Vector2(-4,1),new Vector2(-2.1f,.1f),new Vector2(6,-2.5f)};
        private BoardGraph board;
        private PropertyDefinition[] definitions;
        private Camera cameraRig;
        private RectTransform frame, labelLayer, actions;
        private GameObject menu, resultPanel;
        private TMP_Text header, timer, status, details, journal, leader, selectedName, resultTitle, resultRows;
        private Image portrait, selectionPortrait, dice;
        private readonly Image[] seatPanels=new Image[4];
        private readonly TMP_Text[] seatTexts=new TMP_Text[4];
        private readonly Image[] seatImages=new Image[4];
        private readonly RectTransform[] badges=new RectTransform[24];
        private readonly TMP_Text[] badgeTexts=new TMP_Text[24];
        private readonly Image[] badgeColors=new Image[24];
        private readonly Transform[] tokens=new Transform[4];
        private readonly Transform[] ownership=new Transform[24];
        private readonly Dictionary<int,GameObject[]> levels=new Dictionary<int,GameObject[]>();
        private readonly List<Button> actionButtons=new List<Button>();
        private readonly List<string> messages=new List<string>();
        private readonly Queue<MatchEvent> moves=new Queue<MatchEvent>();
        private readonly int[] characters=new int[4];
        private readonly List<Material> materials=new List<Material>();
        private readonly List<(RectTransform Rect,Vector3 Position)> regionLabels=new List<(RectTransform,Vector3)>();
        private AudioSource effects,music;
        private Button speedButton, soundButton;
        private int chosen, selectedNode;
        private long clockBase;
        private float aiDue, progress;
        private bool fast, muted;
        private MatchEvent moving;
        private Vector3 moveStart;
        private Vector2Int viewport;
        public LocalMatch Match {get;private set;}
        public bool OnMenu=>menu!=null&&menu.activeSelf;
        public bool IsAnimating=>moving!=null||moves.Count>0;
        public long NowMs=>(long)(Time.realtimeSinceStartupAsDouble*1000)-clockBase;

        public void SetContent(TextAsset graph,TextAsset economy,Play01Art resources){boardSource=graph;economySource=economy;art=resources;}
        private void Awake()
        {
            if(art==null||art.Font==null)throw new InvalidOperationException("Import the Play01 art catalog first.");
            Application.runInBackground=true;Application.targetFrameRate=60;Screen.orientation=ScreenOrientation.LandscapeLeft;
            board=BoardJson.Read(boardSource);
            var data=JsonUtility.FromJson<EconomyData>(economySource.text);
            if(data.version!=LocalMatch.ContentVersion)throw new InvalidOperationException("Economy content version mismatch.");
            definitions=data.properties.Select(p=>new PropertyDefinition(p.node,p.region,p.name,p.price,p.rent)).ToArray();
            paperV11=Map02&&transform.Find("Paper Craft District")!=null;
            BuildWorld();BuildUi();if(Map02)ConfigureMap02();SelectCharacter(0);
            effects=gameObject.AddComponent<AudioSource>();effects.playOnAwake=false;effects.volume=.45f;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.clip=art.Sound("board-daylight-loop");music.loop=true;music.volume=.12f;music.Play();
            Resize();Refresh();
        }
        private void Update()
        {
            if(viewport.x!=Screen.width||viewport.y!=Screen.height)Resize();
            if(!paperV11)ProjectLabels();
            if(Match==null||OnMenu||Match.Phase==MatchPhase.Result)return;
            long now=NowMs;
            if(now>=Match.DeadlineMs-2000)
            {
                FlushAnimation();Accept(Match.Tick(now));return;
            }
            Animate();
            timer.text=T("timer",Math.Max(0,(Match.DeadlineMs-now)/1000f));
            if(IsAnimating)return;
            if(Match.ActiveSeat!=Match.HumanSeat&&Time.unscaledTime>=aiDue)
            {
                var choice=Match.ChooseAiAction();Accept(Match.Act(Match.ActiveSeat,Match.Revision,choice.Action,choice.EdgeId,now));
            }
            else if(Match.ActiveSeat==Match.HumanSeat&&Match.Phase==MatchPhase.Roll&&Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame)
                Act(MatchAction.Roll);
            foreach(var button in actionButtons)button.interactable=Match.ActiveSeat==Match.HumanSeat&&!IsAnimating&&
                (button.name!="Purchase"&&button.name!="Upgrade"||Match.CanTrade);
        }
        public void StartMatch(byte[] seed=null)
        {
            if(seed==null){seed=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(seed);}
            clockBase=(long)(Time.realtimeSinceStartupAsDouble*1000);
            Match=new LocalMatch(board,definitions,seed,0,Play01Art.CharacterIds[chosen]);moves.Clear();moving=null;messages.Clear();selectedNode=0;
            for(int i=0;i<4;i++)
            {
                string id=Match.Seats[i].Id;
                characters[i]=Array.IndexOf(Play01Art.CharacterIds,Match.Seats[i].CharacterId);
                Transform visual=paperV11?pawnArt[i]:tokens[i];
                visual.GetComponent<SpriteRenderer>().sprite=art.Chibis[characters[i]];
                visual.localScale=Vector3.one*((paperV11?PawnHeight:1.75f)/art.Chibis[characters[i]].bounds.size.y);
                tokens[i].position=TokenPoint(i,"00");
                tokens[i].gameObject.SetActive(true);
            }
            menu.SetActive(false);resultPanel.SetActive(false);aiDue=Time.unscaledTime+1;
            if(Map02){mapOverview=false;mapManual=false;}
            if(paperV11){inspecting=false;viewedRevision=-1;diceShown=false;feedbackUntil=0;UpdatePaperCamera(true);}
            AddMessage(T("how"));Refresh();PlaySound("click");
        }
        private string Name(int seat)=>T("character."+Play01Art.CharacterIds[characters[seat]]);
        private void SelectCharacter(int index)
        {
            chosen=index;selectedName.text=T("character."+Play01Art.CharacterIds[index]);selectionPortrait.sprite=art.Portraits[index];
            if(selectedAbility!=null)selectedAbility.text=index==5?(paperV11?"二刀流 · 支付通行费时减免 40%":"二刀流 · 2 灵力 · 租金减免 40% · 冷却 1 回合"):"专属能力尚未开放";
            for(int i=0;i<8;i++)
            {
                var image=menu.transform.Find("Surface/Choose "+Play01Art.CharacterIds[i]).GetComponent<Image>();
                if(paperV11)Skin(image,i==chosen?"Crimson":"Indigo");
                else image.color=i==chosen?new Color32(190,213,230,255):new Color32(226,234,241,255);
            }
            if(effects!=null)PlaySound("click");
        }
        private void Act(MatchAction action,string edge=null)
        {
            if(Match==null||OnMenu||IsAnimating||Match.ActiveSeat!=Match.HumanSeat)return;
            Accept(Match.Act(Match.HumanSeat,Match.Revision,action,edge,NowMs));
        }
        private void Accept(MatchReply reply)
        {
            if(!reply.Accepted)return;
            foreach(var e in reply.Events)
            {
                Feedback02(e);
                switch(e.Kind)
                {
                    case MatchEventKind.Rolled:diceShown=true;status.text=T("dice",e.Amount);dice.sprite=art.Dice[e.Amount-1];PlaySound("roll");break;
                    case MatchEventKind.Moved:moves.Enqueue(e);break;
                    case MatchEventKind.Landed:selectedNode=int.Parse(e.Node);AddMessage(T("arrived",Name(e.Seat),T("node."+e.Node)));break;
                    case MatchEventKind.Purchased:AddMessage(T("purchase",Name(e.Seat),e.Amount,T("node."+e.Node)));PlaySound("purchase");break;
                    case MatchEventKind.Upgraded:AddMessage(T("upgraded",Name(e.Seat),T("node."+e.Node),e.Amount));PlaySound("upgrade");break;
                    case MatchEventKind.RentPaid:AddMessage(T("rent",Name(e.Seat),Name(e.OtherSeat),e.Amount));PlaySound("rent");break;
                    case MatchEventKind.PowerGained:AddMessage(T("power",Name(e.Seat),e.Amount));break;
                    case MatchEventKind.FameGained:AddMessage(T("fame",Name(e.Seat)));break;
                    case MatchEventKind.SkillUsed:AddMessage(Name(e.Seat)+"发动二刀流，节省通行费 "+e.Amount);break;
                    case MatchEventKind.Finished:PlaySound("victory");break;
                }
            }
            if(reply.Reason=="timeout")AddMessage(T("timeout"));
            aiDue=Time.unscaledTime+(fast?.35f:1.15f);Refresh();
        }
        private void AddMessage(string text){messages.Add(text);if(messages.Count>3)messages.RemoveAt(0);if(journal!=null)journal.text=string.Join("\n",messages);}
        private void Refresh()
        {
            if(Match==null){header.text=T("local");timer.text="";return;}
            var seats=Match.Seats;
            header.text=T("turn",Match.Round,Name(Match.ActiveSeat));
            portrait.sprite=art.Portraits[characters[Match.ActiveSeat]];
            for(int i=0;i<4;i++)
            {
                if(paperV11){RefreshPaperSeat(i);continue;}
                var seat=seats[i];seatPanels[i].color=i==Match.ActiveSeat?Color.Lerp(Paper,SeatColors[i],.17f):Color.white;
                seatImages[i].sprite=Map02?art.Portraits[characters[i]]:art.Chibis[characters[i]];
                seatTexts[i].text=$"<b>{(char)('A'+i)} · {Name(i)}</b>  <size=18>{(Map02?string.Empty:T(seat.Id=="human"?"you":"ai"))}</size>\n<size=30>{T("cash",seat.Wallet.Cash)}</size>\n"+
                    (seat.Wallet.Debt>0?$"<color=#A43C54>{T("debt",seat.Wallet.Debt)}</color>\n":"")+T("stats",seat.Power,seat.Fame,Match.Properties.Count(p=>p.OwnerSeat==i))+(seat.CharacterId=="youmu"?"\n<size=14>二刀流 "+(seat.SkillCooldownTurns>0?"冷却 "+seat.SkillCooldownTurns:"2灵力 · 就绪")+"</size>":"");
            }
            foreach(var p in Match.Properties)
            {
                int n=int.Parse(p.Definition.Node);bool owned=p.OwnerSeat>=0;
                if(paperV11)ownerStamps[n].text=owned?$"{(char)('A'+p.OwnerSeat)}·{p.Level}":"";
                else
                {
                    badgeColors[n].color=owned?Color.Lerp(Color.white,SeatColors[p.OwnerSeat],.22f):Color.white;
                    badgeTexts[n].text=owned?$"{p.Definition.Node} {(char)('A'+p.OwnerSeat)}{p.Level}":$"{p.Definition.Node}·{p.Definition.Price}";
                }
                ownership[n].gameObject.SetActive(owned);
                if(!paperV11)for(int l=0;l<3;l++)levels[n][l].SetActive(owned&&l==p.Level-1);
                if(owned)
                {
                    var flag=paperV11?ownership[n].GetChild(0):ownership[n];
                    flag.GetComponent<MeshRenderer>().sharedMaterial=Material(SeatColors[p.OwnerSeat]);
                }
            }
            leader.text=T("rankLive",Name(Match.Rankings()[0].Seat));
            if(Match.Phase==MatchPhase.Purchase||Match.Phase==MatchPhase.Upgrade)selectedNode=int.Parse(seats[Match.ActiveSeat].Node);
            RenderDetails();RenderActions();
            if(Match.Phase==MatchPhase.Result){FlushAnimation();ShowResult();}
        }
        private void RenderDetails()
        {
            if(paperV11){RefreshPaperDetails();return;}
            if(Match.Phase==MatchPhase.RentDefense){details.text="<b><size=28>二刀流</size></b>\n消耗 2 灵力 · 冷却 1 回合\n通行费 "+Match.PendingRent+" → "+Match.DefendedRent+"\n节省 "+(Match.PendingRent-Match.DefendedRent)+"\n支付后现金 "+Math.Max(0,Match.Seats[Match.ActiveSeat].Wallet.Cash-Match.DefendedRent);return;}
            string id=selectedNode.ToString("00");
            var p=Match.Properties.SingleOrDefault(p=>p.Definition.Node==id);
            details.text=$"<b><size=28>{T("node."+id)}</size></b>\n\n"+
                (p==null?(id=="03"||id=="09"||id=="12"||id=="15"||id=="23"?T("prototypeNode"):T("income")):
                 p.OwnerSeat<0?T("offer",p.Definition.Price,p.Definition.Rent):T("owned",Name(p.OwnerSeat),p.Level,Match.RentAt(p)));
            if((Match.Phase==MatchPhase.Purchase||Match.Phase==MatchPhase.Upgrade)&&!Match.CanTrade)details.text+="\n\n"+T("cannot");
            else if(Match.Phase==MatchPhase.Purchase||Match.Phase==MatchPhase.Upgrade)details.text+="\n\n现金 "+Match.Seats[Match.ActiveSeat].Wallet.Cash+" → "+(Match.Seats[Match.ActiveSeat].Wallet.Cash-Match.OfferPrice);
        }
        private void RenderActions()
        {
            foreach(var b in actionButtons)Destroy(b.gameObject);actionButtons.Clear();
            if(Match.Phase==MatchPhase.Result)return;
            bool human=Match.ActiveSeat==Match.HumanSeat;
            status.text=human?T(Match.Phase==MatchPhase.Route?"route":"rollHint"):T("thinking",Name(Match.ActiveSeat));
            if(!human)return;
            if(Match.Phase==MatchPhase.RentDefense){ActionButton("UseSkill","二刀流 · 2 灵力",0,()=>Act(MatchAction.UseSkill));ActionButton("Pass","支付 "+Match.PendingRent,1,()=>Act(MatchAction.Pass));}
            else if(Match.Phase==MatchPhase.Roll)ActionButton("Roll",T("roll"),0,()=>Act(MatchAction.Roll));
            else if(Match.Phase==MatchPhase.Route)
            {
                int i=0;foreach(string id in Match.Routes)
                {
                    var e=board.Edges.Single(e=>e.Id==id);string captured=id;
                    ActionButton(id,T(e.Kind==EdgeKind.Main?"main":"shortcut",T("node."+e.ToNodeId)),i++,()=>Act(MatchAction.Route,captured));
                }
            }
            else
            {
                bool buying=Match.Phase==MatchPhase.Purchase;
                string place=T("node."+Match.LandingProperty.Definition.Node);
                ActionButton(buying?"Purchase":"Upgrade",buying?T("buy",place,Match.OfferPrice):T("upgrade",place,Match.LandingProperty.Level+1,Match.OfferPrice),0,()=>Act(buying?MatchAction.Purchase:MatchAction.Upgrade));
                ActionButton("Pass",T("pass"),1,()=>Act(MatchAction.Pass));
            }
            foreach(var button in actionButtons)button.interactable=!IsAnimating&&(button.name!="Purchase"&&button.name!="Upgrade"||Match.CanTrade);
        }
        private void ActionButton(string id,string text,int index,UnityEngine.Events.UnityAction click)
        {
            if(paperV11)PaperActionButton(id,text,index,click);
            else actionButtons.Add(MakeButton(actions,id,text,0,90-index*86,314,72,click));
        }
        private void ShowResult()
        {
            var ranking=Match.Rankings();resultPanel.SetActive(true);
            resultTitle.text=T("finish")+"\n<size=28>"+T("winner",string.Join("、",ranking.Where(r=>r.Rank==1).Select(r=>Name(r.Seat))))+"</size>";
            resultRows.text=string.Join("\n\n",ranking.Select(r=>
                "<size=30><b>"+T("resultRow",r.Rank,Name(r.Seat),r.Score)+"</b></size>\n"+
                T("breakdown",Match.Seats[r.Seat].Wallet.Cash,Match.PurchaseValue(r.Seat),Match.UpgradeValue(r.Seat),Match.Seats[r.Seat].Fame*50,Match.Seats[r.Seat].Wallet.Debt)));
        }
        private void Animate()
        {
            if(moving==null&&moves.Count>0){moving=moves.Dequeue();moveStart=tokens[moving.Seat].position;progress=0;}
            if(moving==null)return;
            progress=Mathf.Min(1,progress+Time.unscaledDeltaTime/(fast?.10f:.24f));
            Vector3 end=TokenPoint(moving.Seat,moving.Node);
            tokens[moving.Seat].position=Vector3.Lerp(moveStart,end,Mathf.SmoothStep(0,1,progress))+Vector3.up*(Mathf.Sin(progress*Mathf.PI)*.3f);
            if(progress>=1){moving=null;PlaySound("move");}
        }
        private void FlushAnimation(){moving=null;moves.Clear();for(int i=0;i<4;i++)tokens[i].position=TokenPoint(i,Match.Seats[i].Node);}
        private Vector3 Point(string id){var p=Map02?Map02Anchors[int.Parse(id)]:Anchors[int.Parse(id)];return new Vector3(p.x,.12f,p.y);}
        private Vector3 TokenPoint(int seat,string node)=>paperV11?Point(node)+Vector3.up*.106f:Point(node)+new Vector3((seat%2-.5f)*(Map02?1.2f:.48f),Map02?.85f:.16f,(seat/2-.5f)*(Map02?2.2f:.4f));

        private void BuildWorld()
        {
            // Clear the whole backbuffer before the inset board camera. Otherwise
            // overlay panels from previous frames remain outside its viewport.
            var background=new GameObject("Full Screen Paper").AddComponent<Camera>();background.transform.SetParent(transform);
            background.depth=-100;background.cullingMask=0;background.clearFlags=CameraClearFlags.SolidColor;background.backgroundColor=Paper;
            cameraRig=new GameObject("Play01 Camera").AddComponent<Camera>();cameraRig.transform.SetParent(transform);
            cameraRig.tag="MainCamera";cameraRig.transform.position=new Vector3(0,26,-24);cameraRig.transform.LookAt(new Vector3(0,0,.5f));
            cameraRig.orthographic=true;cameraRig.orthographicSize=9.2f;cameraRig.backgroundColor=Paper;cameraRig.clearFlags=CameraClearFlags.SolidColor;
            cameraRig.gameObject.AddComponent<AudioListener>();
            var sun=new GameObject("Neutral Daylight 6500K").AddComponent<Light>();sun.transform.SetParent(transform);sun.type=LightType.Directional;
            sun.useColorTemperature=true;sun.colorTemperature=6500;sun.color=Color.white;sun.intensity=1.3f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(52,-28,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.66f,.68f,.72f);RenderSettings.skybox=null;
            if(!Map02){
            Primitive("Board Plinth",PrimitiveType.Cube,new Vector3(0,-.65f,0),new Vector3(26,.45f,21),new Color32(174,184,180,255));
            Primitive("Misty Lake",PrimitiveType.Cylinder,new Vector3(-6,-.35f,6),new Vector3(7,.05f,5),new Color32(151,188,208,255));
            string[] ids={"hakurei-shrine","human-village","magic-forest","scarlet-mansion","youkai-mountain","bamboo-forest","old-hell","netherworld","myouren-temple"};
            Vector3[] centers={new Vector3(10,0,-.3f),new Vector3(-.5f,0,-.5f),new Vector3(6.4f,0,4.7f),new Vector3(-6.3f,0,3.5f),new Vector3(.4f,0,9.2f),new Vector3(2.8f,0,-5.2f),new Vector3(-8.4f,-.18f,-4.6f),new Vector3(9.4f,0,9.4f),new Vector3(-3.4f,0,2.1f)};
            for(int i=0;i<ids.Length;i++)
            {
                var center=centers[i];
                Primitive("Region "+ids[i],PrimitiveType.Cylinder,center+new Vector3(0,-.35f,0),new Vector3(4.1f,.08f,3.2f),i==6?new Color32(183,183,196,255):new Color32(190,213,199,255));
                Spawn(ids[i],center,Vector3.one*.62f);
                regionLabels.Add((null,center+new Vector3(0,2.4f,.4f)));
            }
            }
            if(paperV11)BuildPaperWorld();
            else if(Map02)BuildMap02Scenery();
            foreach(var e in board.Edges)
            {
                var line=new GameObject("Route "+e.Id).AddComponent<LineRenderer>();line.transform.SetParent(transform);
                if(Map02){line.alignment=LineAlignment.TransformZ;line.transform.rotation=Quaternion.Euler(90,0,0);}
                if(paperV11){BuildPaperEdge(e,line);continue;}
                line.sharedMaterial=Material(e.Kind==EdgeKind.Main?(Map02?new Color32(205,193,153,255):new Color32(142,156,163,255)):new Color32(82,140,182,255),true);
                line.startWidth=line.endWidth=Map02?1.8f:(e.Kind==EdgeKind.Main?.10f:.055f);
                Vector3 a=Point(e.FromNodeId),b=Point(e.ToNodeId);line.positionCount=24;
                for(int n=0;n<24;n++){float t=n/23f;line.SetPosition(n,Vector3.Lerp(a,b,t)+(Map02?Vector3.down*.15f:Vector3.zero)+Vector3.up*(!Map02&&e.Kind==EdgeKind.Shortcut?Mathf.Sin(t*Mathf.PI)*.65f:0));}
            }
            foreach(string id in board.NodeIds)
            {
                int n=int.Parse(id);Vector3 p=Point(id);
                if(paperV11)BuildPaperTile(id);
                else Primitive("Node "+id,PrimitiveType.Cylinder,p-new Vector3(0,.1f,0),Map02?new Vector3(3.2f,.09f,3.2f):new Vector3(.95f,.09f,.95f),Map02?new Color(.87f,.84f,.71f):Color.white);
                var flag=Primitive("Owner "+id,PrimitiveType.Cube,p+(paperV11?new Vector3(.95f,.55f,.69f):new Vector3(.5f,.3f,.25f)),
                    paperV11?new Vector3(.074f,.82f,.074f):new Vector3(.12f,.5f,.12f),Ink);
                ownership[n]=flag.transform;
                if(paperV11)MakePaperFlag(flag.transform);
                flag.SetActive(false);
                if(paperV11)continue;
                levels[n]=Enumerable.Range(1,3).Select(level=>{var go=Spawn("level-"+level,p+new Vector3(.6f,0,.5f),Vector3.one*.25f);go.SetActive(false);return go;}).ToArray();
            }
            for(int i=0;i<4;i++){if(paperV11){MakePaperPawn(i);continue;}var go=new GameObject("Seat Token "+i);go.transform.SetParent(transform);go.AddComponent<SpriteRenderer>().sharedMaterial=art.TokenMaterial;go.transform.rotation=cameraRig.transform.rotation;tokens[i]=go.transform;go.SetActive(false);}
            if(!Map02){Spawn("pine-tree",new Vector3(4,0,5.5f),Vector3.one*.65f);Spawn("pine-tree",new Vector3(8,0,5.5f),Vector3.one*.65f);
            Spawn("bamboo-clump",new Vector3(5.5f,0,-6.5f),Vector3.one*.6f);Spawn("bridge",new Vector3(-5,0,6),Vector3.one*.65f);}
        }
        private GameObject Spawn(string id,Vector3 p,Vector3 scale){var go=Instantiate(art.Model(id),p,Quaternion.identity,transform);go.transform.localScale=scale;return go;}
        private Material Material(Color color,bool unlit=false)
        {
            var existing=materials.FirstOrDefault(m=>m.shader.name==(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit")&&m.color==color);if(existing!=null)return existing;
            var mat=new Material(unlit?art.UnlitMaterial:art.LitMaterial);mat.color=color;materials.Add(mat);return mat;
        }
        private GameObject Primitive(string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(transform);go.transform.position=position;go.transform.localScale=scale;
            Destroy(go.GetComponent<Collider>());go.GetComponent<MeshRenderer>().sharedMaterial=Material(color);return go;
        }

        private void BuildUi()
        {
            var canvas=new GameObject("Play01 UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)).GetComponent<Canvas>();canvas.transform.SetParent(transform);canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            frame=Rect(canvas.transform,"Safe Frame",0,0,1920,1080);frame.anchorMin=frame.anchorMax=new Vector2(.5f,.5f);frame.pivot=new Vector2(.5f,.5f);frame.anchoredPosition=Vector2.zero;
            labelLayer=Rect(frame,"Map Labels",0,0,1920,1080);
            for(int n=0;n<24;n++)
            {
                int selected=n;var bg=Panel(labelLayer,"NodeBadge"+n,0,0,76,48,new Color(1,1,1,.95f));badges[n]=bg.rectTransform;badgeColors[n]=bg;
                var button=bg.gameObject.AddComponent<Button>();button.onClick.AddListener(()=>{if(paperV11)InspectPaperNode(selected);else if(Match!=null){selectedNode=selected;RenderDetails();PlaySound("click");}});
                badgeTexts[n]=Text(bg.transform,"Label",n.ToString("00"),0,0,76,48,20,TextAlignmentOptions.Center);
            }
            string[] regions={"hakurei-shrine","human-village","magic-forest","scarlet-mansion","youkai-mountain","bamboo-forest","old-hell","netherworld","myouren-temple"};
            for(int i=0;i<regionLabels.Count;i++){var item=regionLabels[i];regionLabels[i]=(Text(labelLayer,"Region "+regions[i],T("region."+regions[i]),0,0,230,36,22,TextAlignmentOptions.Center).rectTransform,item.Position);}
            Panel(frame,"Header Backing",24,974,1872,82,Color.white);
            Text(frame,"Title",T("title"),44,988,325,60,28);header=Text(frame,"Round","",390,988,1030,60,30);timer=Text(frame,"Timer","",1750,988,120,60,32,TextAlignmentOptions.Right);
            for(int i=0;i<4;i++)
            {
                float y=780-i*178;seatPanels[i]=Panel(frame,"SeatCard"+i,24,y,305,166,Color.white);
                seatImages[i]=Picture(seatPanels[i].transform,"Character",null,4,14,80,130);
                seatTexts[i]=Text(seatPanels[i].transform,"Values","",88,12,211,144,21);
            }
            var right=Panel(frame,"Action Panel",1516,194,380,760,Color.white);
            portrait=Picture(right.transform,"Active Portrait",null,112,510,158,236);
            details=Text(right.transform,"Location","",28,242,324,255,24);
            actions=Rect(right.transform,"Actions",33,34,314,168);
            dice=Picture(right.transform,"Dice",art.Dice[0],24,652,68,68);
            status=Text(frame,"Status","",370,180,1100,54,28,TextAlignmentOptions.Center);
            Panel(frame,"Journal Backing",350,24,1138,144,Color.white);journal=Text(frame,"Journal","",374,38,1090,118,23);
            leader=Text(frame,"Leader","",1518,144,370,36,22);Text(frame,"Map Note",T("mapNote"),355,925,1128,35,20,TextAlignmentOptions.Center);
            Text(frame,"Map Legend",T("legend"),355,884,1128,36,19,TextAlignmentOptions.Center);
            speedButton=MakeButton(frame,"Speed",T("fast"),1518,80,180,50,()=>{fast=!fast;speedButton.GetComponentInChildren<TMP_Text>().text=T(fast?"normal":"fast");PlaySound("click");});
            soundButton=MakeButton(frame,"Sound",T("soundOn"),1710,80,180,50,()=>{muted=!muted;effects.mute=music.mute=muted;soundButton.GetComponentInChildren<TMP_Text>().text=T(muted?"soundOff":"soundOn");});
            BuildMenu();BuildResult();
            if(FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length!=0)throw new InvalidOperationException("Preserve the existing scene EventSystem; Play01 must be isolated.");
            var events=new GameObject("Play01 EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(transform);
        }
        private void BuildMenu()
        {
            menu=Panel(frame,"Start Menu",0,0,1920,1080,Paper).gameObject;
            var surface=Panel(menu.transform,"Surface",100,92,1720,872,new Color(.975f,.98f,.986f,1)).transform;
            Text(surface,"Title",T("title"),70,746,1000,112,56);Text(surface,"Subtitle",T("subtitle"),75,702,900,42,25);
            Text(surface,"Local",T("local"),75,630,1080,50,32);Text(surface,"Choose",T("select"),75,552,1000,42,28);
            for(int i=0;i<8;i++)
            {
                int index=i;float x=75+(i%4)*228,y=314-(i/4)*206;
                var b=MakeButton(surface,"Choose "+Play01Art.CharacterIds[i],"",x,y,208,188,()=>SelectCharacter(index));
                b.GetComponent<Image>().color=new Color32(226,234,241,255);
                Picture(b.transform,"Chibi",art.Chibis[i],40,45,128,140);Text(b.transform,"Name",T("character."+Play01Art.CharacterIds[i]),0,8,208,35,23,TextAlignmentOptions.Center);
            }
            selectionPortrait=Picture(surface,"Selected Portrait",art.Portraits[0],1160,192,370,574);
            selectedName=Text(surface,"Selected Name","",1090,140,530,48,32,TextAlignmentOptions.Center);
            MakeButton(surface,"Start",T("start"),1150,46,410,78,()=>StartMatch());
            Text(surface,"How",T("how"),75,50,960,65,24);Text(surface,"Scope",T("scope"),75,12,1050,30,19);
        }
        private void BuildResult()
        {
            resultPanel=Panel(frame,"Result",180,92,1560,872,new Color(.975f,.98f,.986f,.99f)).gameObject;
            resultTitle=Text(resultPanel.transform,"Title","",64,716,1432,116,46);
            resultRows=Text(resultPanel.transform,"Scores","",64,242,1432,450,25);
            Text(resultPanel.transform,"Scoring",T("scoring"),64,144,1432,72,24);
            MakeButton(resultPanel.transform,"Restart",T("again"),836,40,300,78,()=>StartMatch());
            MakeButton(resultPanel.transform,"Back",T("back"),1156,40,300,78,()=>{Match=null;resultPanel.SetActive(false);menu.SetActive(true);});
            resultPanel.SetActive(false);
        }
        private void Resize()
        {
            viewport=new Vector2Int(Screen.width,Screen.height);Canvas.ForceUpdateCanvases();
            var canvas=frame.GetComponentInParent<Canvas>();Rect safe=Screen.safeArea;
            float scale=Mathf.Min(safe.width/(1920*canvas.scaleFactor),safe.height/(1080*canvas.scaleFactor));frame.localScale=Vector3.one*Mathf.Min(1,scale);
            Vector2 center=safe.center-new Vector2(Screen.width,Screen.height)*.5f;frame.anchoredPosition=center/canvas.scaleFactor;
            Vector3[] corners=new Vector3[4];frame.GetWorldCorners(corners);
            float factor=canvas.scaleFactor*frame.localScale.x;
            if(paperV11){cameraRig.rect=new Rect(0,0,1,1);return;}
            cameraRig.rect=new Rect((corners[0].x+340*factor)/Screen.width,(corners[0].y+238*factor)/Screen.height,1156*factor/Screen.width,680*factor/Screen.height);
        }
        private void ProjectLabels()
        {
            if(frame==null)return;
            for(int n=0;n<24;n++)PlaceLabel(badges[n],Point(n.ToString("00"))+new Vector3(0,-.2f,-.4f));
            foreach(var item in regionLabels)if(item.Rect!=null)PlaceLabel(item.Rect,item.Position);
        }
        private void PlaceLabel(RectTransform rect,Vector3 world)
        {
            Vector3 screen=cameraRig.WorldToScreenPoint(world);RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,screen,null,out Vector2 point);
            rect.anchoredPosition=point+frame.sizeDelta*.5f-new Vector2(rect.rect.width*.5f,rect.rect.height*.5f);
        }
        private static RectTransform Rect(Transform parent,string name,float x,float y,float width,float height)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=Vector2.zero;rt.pivot=Vector2.zero;rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(width,height);return rt;
        }
        private Image Panel(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();image.color=color;return image;
        }
        private Image Picture(Transform parent,string name,Sprite sprite,float x,float y,float w,float h)
        {
            var image=Panel(parent,name,x,y,w,h,Color.white);image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;return image;
        }
        private TMP_Text Text(Transform parent,string name,string value,float x,float y,float w,float h,float size,TextAlignmentOptions alignment=TextAlignmentOptions.TopLeft)
        {
            var text=Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();text.font=art.Font;text.text=value;text.fontSize=size;text.color=Ink;text.alignment=alignment;text.raycastTarget=false;
            text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Truncate;return text;
        }
        private Button MakeButton(Transform parent,string name,string label,float x,float y,float w,float h,UnityEngine.Events.UnityAction action)
        {
            var image=Panel(parent,name,x,y,w,h,Accent);var b=image.gameObject.AddComponent<Button>();var colors=b.colors;
            colors.normalColor=Color.white;colors.highlightedColor=new Color(.86f,.92f,1);colors.pressedColor=new Color(.7f,.8f,.9f);colors.selectedColor=colors.highlightedColor;colors.disabledColor=new Color(.6f,.64f,.68f,.7f);b.colors=colors;
            Text(b.transform,"Caption",label,10,6,w-20,h-12,25,TextAlignmentOptions.Center).color=Color.white;b.onClick.AddListener(action);return b;
        }
        private void PlaySound(string id){if(effects!=null&&!muted)effects.PlayOneShot(art.Sound(id));}
        private void OnDestroy()
        {
            foreach(var material in materials)if(material!=null)Destroy(material);
            foreach(var sprite in paperSkins.Values)Destroy(sprite);
        }
        [Serializable] private sealed class EconomyData{public string version="";public PropertyData[] properties=Array.Empty<PropertyData>();}
        [Serializable] private sealed class PropertyData{public string node="",region="",name="";public int price,rent;}
    }
}
