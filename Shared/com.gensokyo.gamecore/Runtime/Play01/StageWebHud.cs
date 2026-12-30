// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GP.Play01
{
    public sealed partial class StageWebClient
    {
        readonly List<Button> actionButtons=new List<Button>();
        bool wide;
        float mapWidth;
        float HeaderBottom=>wide?104:154;
        readonly Image[] seatAccents=new Image[4],seatMarkerBackings=new Image[4],cashCoins=new Image[4];
        readonly float[] cashDisplayed=new float[4],cashFrom=new float[4],cashStarted=new float[4];
        readonly int[] cashTarget=new int[4];
        readonly bool[] cashInitialized=new bool[4];
        readonly Dictionary<Sprite,Sprite> portraitCrops=new Dictionary<Sprite,Sprite>();
        readonly Image[] seatBands=new Image[4];
        static readonly Color32[] SeatTints={new Color32(154,47,62,255),new Color32(41,93,143,255),new Color32(33,112,91,255),new Color32(111,71,143,255)};
        RectTransform headerArt,headerBand,clockIcon;
        TMP_Text gameTitle;
        Image receiptPlate;
        TMP_InputField claimInput;
        RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        Image Fill(Transform parent,string name,float x,float y,float w,float h,Color color,string surface="")
        {
            var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
            if(surface.Length>0){
                if(surface=="Crimson")surface="StagePrimary";
                else if(surface=="Ivory")surface="StageSecondary";
                else if(surface=="Indigo")surface="StageInk";
                if(!surfaces.TryGetValue(surface,out var skin)){
                    skin=GensokyoParty.Quick36.FestivalPrint.Slice(surface);surfaces[surface]=skin;
                }
                if(skin){image.sprite=skin;image.type=Image.Type.Tiled;image.fillCenter=true;}
            }
            return image;
        }
        TMP_Text Label(Transform parent,string text,float x,float y,float w,float h,float size,Color color,bool bold=false)
        {
            var label=Rect(parent,"Text",x,y,w,Mathf.Max(h,Mathf.Ceil(size*1.55f))).gameObject.AddComponent<TextMeshProUGUI>();label.font=bold&&size>=16?GensokyoParty.Quick36.FestivalPrint.Serif(Art.Font):Art.Font;label.text=text;label.fontSize=size;
            label.color=color;label.fontStyle=bold&&size<16?FontStyles.Bold:FontStyles.Normal;label.textWrappingMode=TextWrappingModes.Normal;
            label.overflowMode=TextOverflowModes.Truncate;label.raycastTarget=false;label.margin=Vector4.zero;label.characterSpacing=0;
            return label;
        }
        Sprite PortraitCrop(Sprite source)
        {
            if(!source)return null;
            if(portraitCrops.TryGetValue(source,out var cached))return cached;
            var sourceRect=source.rect;float cropHeight=sourceRect.height*.30f,cropWidth=Mathf.Min(sourceRect.width,cropHeight*1.7f);
            var crop=new UnityEngine.Rect(sourceRect.x+(sourceRect.width-cropWidth)*.5f,sourceRect.y+sourceRect.height-cropHeight,cropWidth,cropHeight);
            var sprite=Sprite.Create(source.texture,crop,new Vector2(.5f,.5f),source.pixelsPerUnit);
            portraitCrops.Add(source,sprite);return sprite;
        }
        static readonly string[] Seals={"币","灵","名","图","风","许","护","花","巫","时","剑","隙","闻","异","商","处"};
        // The same carved seals as the public screen. A tint marks a dark ground and prints the seal in cream.
        Image Symbol(Transform parent,string name,int row,int column,float x,float y,float size,Color tint=default)
        {
            var seal=Fill(parent,name,x,y,size,size,tint.a>0?Paper:Red,"StageSeal");seal.type=Image.Type.Simple;
            var glyph=Label(seal.transform,Seals[row*4+column],0,0,size,size,size*.78f,tint.a>0?Ink:Paper);
            glyph.font=GensokyoParty.Quick36.FestivalPrint.Brush(Art.Font);glyph.alignment=TextAlignmentOptions.Center;glyph.overflowMode=TextOverflowModes.Overflow;glyph.textWrappingMode=TextWrappingModes.NoWrap;
            glyph.rectTransform.anchorMin=Vector2.zero;glyph.rectTransform.anchorMax=Vector2.one;glyph.rectTransform.offsetMin=glyph.rectTransform.offsetMax=Vector2.zero;
            return seal;
        }
        void StyleButton(Button button)
        {
            GensokyoParty.Quick36.FestivalPrint.Style(button);
        }
        Button OptionButton(Transform parent,string id,float x,float y,float w,float h,string surface,Action click,bool enabled)
        {
            var image=Fill(parent,"Action:"+id,x,y,w,h,Color.white,surface);image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;StyleButton(button);
            button.interactable=enabled;button.onClick.AddListener(()=>click());actionButtons.Add(button);return button;
        }
        void UpdateCashCounters()
        {
            for(int i=0;i<cash.Length;i++){
                if(cash[i]==null||!cashInitialized[i]||State==null||!State.started||State.seats[i].eliminated)continue;
                float t=Mathf.Clamp01((Time.unscaledTime-cashStarted[i])/.42f),ease=1-Mathf.Pow(1-t,3);
                int value=Mathf.RoundToInt(Mathf.Lerp(cashFrom[i],cashTarget[i],ease));
                if(value!=Mathf.RoundToInt(cashDisplayed[i]))cash[i].text=value+" 币";
                cashDisplayed[i]=value;
            }
        }
        Button Button(Transform parent,string id,string text,float x,float y,float w,float h,Action click,bool primary=false,bool enabled=true)
        {
            var image=Fill(parent,"Action:"+id,x,y,w,h,Color.white,primary?"Crimson":"Ivory");image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            StyleButton(button);
            button.interactable=enabled;button.onClick.AddListener(()=>click());
            var title=Label(image.transform,text,10,5,w-20,h-10,16,primary?Color.white:Ink,true);title.alignment=TextAlignmentOptions.Midline;
            if(id.StartsWith("intent:",StringComparison.Ordinal))actionButtons.Add(button);
            return button;
        }
        void Setting(Transform parent,string name,string text,float y,bool value,Action<bool> change)
        {
            var row=Fill(parent,name,0,y,uiWidth-24,52,Color.clear);row.raycastTarget=true;
            Fill(row.transform,"Box",4,12,28,28,Color.white);
            var check=Fill(row.transform,"Selected",10,18,16,16,Red);
            Label(row.transform,text,44,12,uiWidth-76,28,16,Ink,true);
            var toggle=row.gameObject.AddComponent<Toggle>();toggle.targetGraphic=row;toggle.graphic=check;toggle.SetIsOnWithoutNotify(value);toggle.onValueChanged.AddListener(v=>change(v));
        }
        void BuildHeader()
        {
            header=Rect(root,"Four portraits and round",0,0,480,HeaderBottom);
            headerArt=Fill(header,"Silk",0,0,480,126,GensokyoParty.Quick36.FestivalPrint.Washi,"StageFibre").rectTransform;
            headerBand=Fill(header,"Situation band",0,126,480,28,Paper).rectTransform;
            gameTitle=Label(header,"幻想乡巡游",10,1,156,20,15,Ink);gameTitle.alignment=TextAlignmentOptions.TopLeft;gameTitle.font=GensokyoParty.Quick36.FestivalPrint.Brush(Art.Font);
            for(int i=0;i<4;i++){
                float x=i*120;
                var image=Fill(header,"Portrait:"+i,x+2,22,116,64,Color.white);image.preserveAspect=true;portraits[i]=image;
                seatBands[i]=Fill(header,"Portrait caption shade:"+i,x,80,120,46,Color.white,"StageSilk");
                seatMarkerBackings[i]=Fill(header,"Seat marker backing:"+i,x+5,81,24,18,Color.white,"Crimson");
                markers[i]=Label(header,"",x+6,80,22,19,11,Paper,true);markers[i].alignment=TextAlignmentOptions.Midline;
                names[i]=Label(header,"",x+32,80,82,21,13,Color.white,true);names[i].alignment=TextAlignmentOptions.MidlineLeft;
                cashCoins[i]=Symbol(header,"Cash coin:"+i,0,0,x+7,104,15);
                cash[i]=Label(header,"",x+25,102,91,22,14,Paper,true);
                cash[i].enableAutoSizing=true;cash[i].fontSizeMin=11;cash[i].fontSizeMax=14;
                seatAccents[i]=Fill(header,"Active seat underline:"+i,x+5,124,110,2,Gold);seatAccents[i].gameObject.SetActive(false);
            }
            clockIcon=Symbol(header,"Round clock icon",2,1,0,3,17).rectTransform;
            clock=Label(header,"",uiWidth-106,0,86,22,14,Paper,true);clock.alignment=TextAlignmentOptions.Right;
            notice=Label(header,"正在连接主机",12,128,uiWidth-24,21,14,Ink,true);
            notice.enableAutoSizing=true;notice.fontSizeMin=11;notice.fontSizeMax=14;
            receiptPlate=Fill(root,"Movement receipt card",12,HeaderBottom+8,Mathf.Max(180,uiWidth-96),36,Color.white,"Indigo");receiptPlate.gameObject.SetActive(false);
            receipt=Label(root,"",22,HeaderBottom+9,Mathf.Max(160,uiWidth-116),32,14,Paper,true);receipt.alignment=TextAlignmentOptions.MidlineLeft;receipt.gameObject.SetActive(false);
        }
        void UpdateHeader()
        {
            if(State==null||State.seats.Length!=4)return;
            float width=mapWidth/4;
            for(int i=0;i<4;i++){
                var seat=State.seats[i];int hero=Mathf.Max(0,Array.IndexOf(heroes,seat.character));float x=width*i;
                portraits[i].sprite=PortraitCrop(Art.Portraits[artIds[hero]]);
                portraits[i].rectTransform.anchoredPosition=new Vector2(x+2,-22);portraits[i].rectTransform.sizeDelta=new Vector2(width-4,64);
                bool mine=i==State.seat;
                seatBands[i].rectTransform.anchoredPosition=new Vector2(x,-80);seatBands[i].rectTransform.sizeDelta=new Vector2(width,46);
                names[i].rectTransform.anchoredPosition=new Vector2(x+6,-80);names[i].rectTransform.sizeDelta=new Vector2(width-10,21);
                names[i].alignment=TextAlignmentOptions.MidlineLeft;
                cashCoins[i].rectTransform.anchoredPosition=new Vector2(x+7,-104);cashCoins[i].rectTransform.sizeDelta=new Vector2(15,15);
                cash[i].rectTransform.anchoredPosition=new Vector2(x+25,-102);cash[i].rectTransform.sizeDelta=new Vector2(width-32,22);
                markers[i].rectTransform.anchoredPosition=new Vector2(x+2,-57);markers[i].rectTransform.sizeDelta=new Vector2(22,19);
                seatMarkerBackings[i].rectTransform.anchoredPosition=new Vector2(x+1,-56);seatMarkerBackings[i].rectTransform.sizeDelta=new Vector2(24,22);
                seatAccents[i].rectTransform.anchoredPosition=new Vector2(x+5,-124);seatAccents[i].rectTransform.sizeDelta=new Vector2(width-10,2);
                names[i].text=(char)('A'+i)+" "+shortNames[hero];
                if(!State.started||seat.eliminated){
                    cashInitialized[i]=false;
                    cash[i].text=seat.eliminated?"已破产":seat.ready?"已准备":seat.claimed?"已入场":"待入场";
                }
                else if(!cashInitialized[i]||State.finished){cashDisplayed[i]=cashFrom[i]=cashTarget[i]=seat.cash;cashStarted[i]=Time.unscaledTime;cashInitialized[i]=true;cash[i].text=seat.cash+" 币";}
                else if(cashTarget[i]!=seat.cash){cashFrom[i]=cashDisplayed[i];cashTarget[i]=seat.cash;cashStarted[i]=Time.unscaledTime;}
                bool acting=State.started&&!State.finished&&!State.paused&&i==State.decisionSeat;
                // The acting seat is one solid block of its own pigment; the rest stay on bare paper.
                seatBands[i].sprite=null;seatBands[i].color=acting?SeatTints[i]:new Color32(231,218,188,255);
                names[i].color=cash[i].color=acting?Paper:Ink;
                if(wide){
                    portraits[i].rectTransform.anchoredPosition=new Vector2(x+2,-2);
                    portraits[i].rectTransform.sizeDelta=new Vector2(width-4,32);
                    seatBands[i].rectTransform.anchoredPosition=new Vector2(x,-32);
                    names[i].rectTransform.anchoredPosition=new Vector2(x+5,-32);
                    cashCoins[i].rectTransform.anchoredPosition=new Vector2(x+6,-55);
                    cash[i].rectTransform.anchoredPosition=new Vector2(x+24,-53);
                    markers[i].rectTransform.anchoredPosition=new Vector2(x+1,-8);
                    seatMarkerBackings[i].rectTransform.anchoredPosition=new Vector2(x,-7);
                    seatAccents[i].rectTransform.anchoredPosition=new Vector2(x+5,-76);
                }
                portraits[i].color=seat.eliminated?Color.gray:Color.white;
                markers[i].text=mine?"我":"";
                seatMarkerBackings[i].gameObject.SetActive(mine);
                seatAccents[i].gameObject.SetActive(acting);markers[i].color=Color.white;
            }
            int activeHero=Mathf.Max(0,Array.IndexOf(heroes,State.seats[State.decisionSeat].character));
            notice.text=message.Length>0?message:State.paused?"主机已暂停":!State.started?"入场后等待主持开场":State.finished?"十二轮结束":Urgent?(char)('A'+State.active)+" 向我追讨 60 币":
                (char)('A'+State.decisionSeat)+" "+shortNames[activeHero]+"行动 · "+PhaseTitle(State.phase);
            if(State.started&&!State.finished&&message.Length==0)notice.text=State.round+"/"+State.roundLimit+"轮 · "+notice.text+(QuickMatch.StageRentTrend(State.round).Length>0?" · "+QuickMatch.StageRentTrend(State.round):"");
            if(snapshot.scenario=="rehearsal")notice.text="演练 · "+notice.text;
            UpdateReceiptPresentation();
        }
        void UpdateReceiptPresentation()
        {
            if(!receipt)return;
            bool active=State!=null&&State.started&&!State.finished&&Time.unscaledTime<receiptUntil&&receiptText.Length>0;
            receipt.text=active&&!wide?receiptText:"";
            receipt.gameObject.SetActive(receipt.text.Length>0);
            if(receiptPlate)receiptPlate.gameObject.SetActive(receipt.text.Length>0);
            if(wide&&active&&message.Length==0)notice.text=receiptText;
        }
        static string PhaseTitle(string phase)=>phase=="roll"?"准备出发":phase=="dice"?"调整点数":phase=="route"?"选择路线":phase=="buy"?"决定购入":phase=="upgrade"?"决定扩建":phase=="response"?"追讨应答":phase=="rent"?"支付通行费":phase=="event"?"事件决定":phase=="finished"?"巡游结束":"等待决定";
        void Resize()
        {
            lastScreen=new Vector2(Screen.width,Screen.height);canvas.scaleFactor=Mathf.Max(.5f,BridgePixelRatio());
            uiWidth=Mathf.Min(480,Screen.width/canvas.scaleFactor);uiHeight=Screen.height/canvas.scaleFactor;
            float fullWidth=Screen.width/canvas.scaleFactor;
            wide=fullWidth>uiHeight&&fullWidth>=600;
            if(wide)uiWidth=Mathf.Clamp(fullWidth*.40f,320,410);
            mapWidth=wide?fullWidth-uiWidth:uiWidth;
            topInset=BridgeSafeTop();bottomInset=BridgeSafeBottom();root.sizeDelta=new Vector2(mapWidth+(wide?uiWidth:0),uiHeight);header.sizeDelta=new Vector2(mapWidth,HeaderBottom);
            header.anchoredPosition=new Vector2(0,-topInset);clock.rectTransform.anchoredPosition=new Vector2(mapWidth-106,wide?-79:0);
            clock.color=Ink;
            gameTitle.gameObject.SetActive(!wide);
            headerArt.sizeDelta=new Vector2(mapWidth,HeaderBottom-28);
            headerBand.anchoredPosition=new Vector2(0,28-HeaderBottom);headerBand.sizeDelta=new Vector2(mapWidth,28);
            clockIcon.anchoredPosition=new Vector2(mapWidth-104,wide?-82:-3);
            notice.rectTransform.anchoredPosition=new Vector2(10,26-HeaderBottom);notice.rectTransform.sizeDelta=new Vector2(mapWidth-(wide?120:24),23);
            float receiptWidth=Mathf.Max(180,mapWidth-96);
            receiptPlate.rectTransform.anchoredPosition=new Vector2(12,-(topInset+HeaderBottom+8));receiptPlate.rectTransform.sizeDelta=new Vector2(receiptWidth,36);
            receipt.rectTransform.anchoredPosition=new Vector2(22,-(topInset+HeaderBottom+9));receipt.rectTransform.sizeDelta=new Vector2(Mathf.Max(160,receiptWidth-20),32);
            layoutKey="";Render();UpdateHeader();
        }
        void RenderIfChanged()
        {
            if(State==null)return;
            string key=State.sessionId+":"+State.version+":"+State.seat+":"+State.busy+":"+State.phase+":"+string.Join(",",State.actions.Select(a=>a.id))+":"+posting+":"+resuming+":"+CanAct+":"+(animation!=null)+":"+message;
            if(key!=layoutKey){layoutKey=key;Render();}
        }
        void Render()
        {
            if(!root)return;
            string code=claimInput?claimInput.text:"";
            if(dock){dock.gameObject.SetActive(false);Destroy(dock.gameObject);}if(tools){tools.gameObject.SetActive(false);Destroy(tools.gameObject);}
            actionButtons.Clear();claimInput=null;UpdateHeader();
            bool own=State!=null&&State.seat>=0,acting=own&&State.seat==State.decisionSeat&&State.started&&!State.finished;
            dockHeight=!own?178:State.finished?294:!State.started?226:!acting||State.busy||State.paused?72:State.phase=="roll"?158:State.phase=="route"?254:State.phase=="response"||State.phase=="rent"?State.actions.Length>2?60+State.actions.Length*80:250:State.phase=="buy"?250:State.phase=="dice"?Mathf.Max(270,84+State.actions.Length*62):State.phase=="draw"?300:Mathf.Max(222,54+State.actions.Length*64);
            if(panel.Length>0&&!Urgent)dockHeight=Mathf.Min(390,uiHeight-topInset-(wide?bottomInset:220));
            dock=Rect(root,"Situation",wide?mapWidth:0,uiHeight-dockHeight-bottomInset,uiWidth,dockHeight+bottomInset);
            bool purchase=acting&&!State.busy&&!State.paused&&panel.Length==0&&State.phase=="buy";
            Fill(dock,"Paper edge",0,0,uiWidth,dockHeight+bottomInset,Color.white,purchase?"StageSilk":"StageCard");
            world.ViewCamera.rect=wide?new UnityEngine.Rect(0,bottomInset/uiHeight,mapWidth/(mapWidth+uiWidth),
                1-(bottomInset+topInset+HeaderBottom)/uiHeight):new UnityEngine.Rect(0,(dockHeight+bottomInset)*canvas.scaleFactor/Screen.height,1,
                Mathf.Max(.12f,1-(dockHeight+bottomInset+topInset+HeaderBottom)*canvas.scaleFactor/Screen.height));
            tools=Rect(root,"Scene controls",mapWidth-uiWidth,topInset+HeaderBottom+4,uiWidth,102);
            if(wide){
                float available=uiHeight-dockHeight-bottomInset-topInset;
                var rail=Fill(tools,"Side rail",uiWidth,-HeaderBottom-4-topInset,uiWidth,uiHeight, GensokyoParty.Quick36.FestivalPrint.Navy);
                if(own&&available>64&&!State.finished){
                    int me=State.seat;
                    float profileY=topInset+(available-58)*.5f;
                    var face=Fill(rail.transform,"My portrait",10,profileY,96,56,Color.white);
                    face.sprite=portraits[me].sprite;face.preserveAspect=true;
                    Label(rail.transform,names[me].text,116,profileY,uiWidth-126,27,18,Paper,true);
                    Label(rail.transform,State.seats[me].place+" · 灵力 "+State.seats[me].power,116,profileY+30,uiWidth-126,25,15,Gold,true);
                }
                tools.SetAsFirstSibling();
            }
            Button(tools,"follow","跟随",uiWidth-64,0,56,48,()=>{world.SetOverview(false);world.SetFocus(State?.decisionSeat??0);panel="";Render();});
            Button(tools,"map",world.IsOverview?"返回":"全图",uiWidth-64,54,56,48,()=>{world.SetOverview(!world.IsOverview);Render();},world.IsOverview);
            var gesture=Fill(root,"Map gestures",0,topInset+HeaderBottom+54,mapWidth-70,Mathf.Max(0,uiHeight-(wide?0:dockHeight)-bottomInset-topInset-HeaderBottom-54),Color.clear);
            if(mapGesture){mapGesture.gameObject.SetActive(false);Destroy(mapGesture.gameObject);}mapGesture=gesture.gameObject.AddComponent<StageMapGesture>();mapGesture.World=world;gesture.raycastTarget=true;
            gesture.transform.SetSiblingIndex(header.GetSiblingIndex());
            if(!own){ClaimPanel(code);return;}
            if(panel.Length>0&&!Urgent){PrivatePanel();return;}
            if(State.finished){FinalPanel();return;}
            if(!State.started){
                Label(dock,"已认领 "+(char)('A'+State.seat)+" 席",12,10,uiWidth-24,32,20,Ink,true);
                float tab=(uiWidth-24)/4;
                for(int i=0;i<4;i++){int hero=i;Button(dock,"intent:hero:"+i,shortNames[i],12+i*tab,49,tab-4,48,()=>Submit("hero:"+hero),State.seats[State.seat].character==heroes[i],CanAct);}
                int pick=Mathf.Max(0,Array.IndexOf(heroes,State.seats[State.seat].character));
                Label(dock,SkillSummary[pick],12,104,uiWidth-24,32,15,Muted,true);
                Button(dock,"intent:ready",State.seats[State.seat].ready?"已准备 · 等待开场":"准备好了",12,143,uiWidth-24,54,()=>Submit("ready"),true,CanAct);
                return;
            }
            if(!acting||State.busy||State.paused){
                Label(dock,State.paused?"主机已暂停":State.seats[State.seat].eliminated?"已退出行动 · 继续观战":State.busy?"正在走向落点":"等待 "+(char)('A'+State.decisionSeat)+" 席行动",12,12,uiWidth-94,28,16,Ink,true);
                Button(dock,"private","符卡 "+State.hand.Length,wide?12-mapWidth:uiWidth-90,9,78,48,()=>{panel="cards";Render();});return;
            }
            if(State.phase=="roll"){
                Symbol(dock,"Power",0,1,14,9,22);
                Label(dock,"灵力 "+State.seats[State.seat].power,40,8,75,26,16,Ink,true);
                Label(dock,"符卡 "+State.hand.Length,117,8,72,26,16,Ink,true);
                for(int i=0;i<State.hand.Length&&i<3;i++)Symbol(dock,"Held card "+i,1,CardColumn(State.hand[i]),193+i*30,6,27);
                Button(dock,"intent:roll",posting?"等待主机受理":"掷骰出发",12,40,uiWidth-24,54,()=>Submit("roll"),true,CanAct&&animation==null);
                Button(dock,"private","符卡 / 技能 / 商铺",wide?12-mapWidth:12,101,wide?190:uiWidth-24,48,()=>{panel="cards";Render();});return;
            }
            if(State.phase=="route"){RoutePanel();return;}
            if(State.phase=="buy"){BuyPanel();return;}
            Label(dock,PhaseTitle(State.phase),12,10,uiWidth-100,28,21,Urgent?Red:Ink,true);
            if(State.phase=="dice")Label(dock,"原骰 "+snapshot.raw+" · 确认后前进",12,43,uiWidth-24,26,16,Muted);
            float y=State.phase=="dice"?78:50;int count=State.actions.Length;
            foreach(var action in State.actions){
                float height=count<=2?84:State.phase=="response"||State.phase=="rent"?72:54;
                ActionButton(action,12,y,uiWidth-24,height,y<100);y+=height+8;
            }
        }
        StageMapGesture mapGesture;
        void ClaimPanel(string code)
        {
            Label(dock,"加入这场巡游",12,10,uiWidth-24,28,22,Ink,true);
            Label(dock,message.Length>0?message:"输入主持给你的席位码",12,43,uiWidth-24,42,16,Muted);
            var box=Fill(dock,"Seat code",12,90,uiWidth-122,52,Color.white);box.raycastTarget=true;
            var text=Label(box.transform,"",12,4,uiWidth-146,44,20,Ink,true);
            claimInput=box.gameObject.AddComponent<TMP_InputField>();claimInput.textViewport=box.rectTransform;claimInput.textComponent=text;claimInput.characterLimit=8;claimInput.contentType=TMP_InputField.ContentType.Alphanumeric;
            var placeholder=Label(box.transform,"席位码",12,4,uiWidth-146,44,18,Muted);claimInput.placeholder=placeholder;claimInput.text=code;
            Button(dock,"claim","入场",uiWidth-102,90,90,52,()=>Claim(claimInput.text),true,!posting&&snapshot!=null);
            Label(dock,posting?"正在认领席位":"私牌仅本席可见",12,149,uiWidth-24,24,14,Muted);
        }
        StageDecisionQuote Quote(string id)=>snapshot.decisions.FirstOrDefault(q=>q.action==id);
        string Consequence(StageDecisionQuote q)
        {
            if(q==null)return "";
            string sale=q.bill.sales.Length>0?"变卖 "+string.Join("、",q.bill.sales.Select(i=>snapshot.board[i].name))+" · ":q.bill.shortfall>0?"资产不足 · ":"";
            if(q.bill.shortfall>0)sale+="将破产 · ";
            return sale+"余 "+q.bill.after+" 币"+(q.power>0?" · 耗 "+q.power+" 灵力":"");
        }
        void ActionButton(StageAction action,float x,float y,float w,float h,bool primary)
        {
            var q=Quote(action.id);string title=action.label;
            if(q!=null){
                title=action.id=="reimu"?"梦想封印 · 免付":action.id=="barrier"?"结界 · 支付 "+q.bill.paid:action.id=="spirit"?"灵力抵挡 · 支付 "+q.bill.paid:action.id=="pay"?"直接支付 "+q.bill.paid:action.id=="pass"?"经过":action.label;
                title+="\n<size=14>"+Consequence(q)+"</size>";
            }
            Button(dock,"intent:"+action.id,title,x,y,w,h,()=>Submit(action.id),primary,CanAct&&(animation==null||Urgent));
        }
        void BuyPanel()
        {
            var quote=Quote("buy");var discount=Quote("license");
            Label(dock,quote?.place??discount?.place??State.seats[State.seat].place,12,7,uiWidth-164,32,20,Paper,true);
            Fill(dock,"Shop name vermilion brush",12,37,56,2,Red);
            Symbol(dock,"Current cash coin",0,0,uiWidth-151,12,23,Gold);
            Label(dock,"持有",uiWidth-124,3,48,18,12,new Color32(198,207,189,255),true);
            var currentCash=Label(dock,"",uiWidth-130,12,112,23,18,Gold,true);currentCash.alignment=TextAlignmentOptions.MidlineRight;
            currentCash.text=State.seats[State.seat].cash+" 币";
            float y=48;var buy=State.actions.FirstOrDefault(a=>a.id=="buy");
            if(buy!=null&&quote!=null){
                var button=OptionButton(dock,"intent:buy",12,y,uiWidth-24,56,"Crimson",()=>Submit("buy"),CanAct&&animation==null);
                Symbol(button.transform,"Purchase coin",0,0,12,13,30,new Color32(255,244,219,255));
                Label(button.transform,"直接购入",52,1,uiWidth-195,22,16,Color.white,true);
                Label(button.transform,"实付 "+quote.bill.paid+" 币",52,22,uiWidth-214,24,18,Color.white,true);
                var remaining=Label(button.transform,"余 "+quote.bill.after+" 币",uiWidth-170,15,108,26,14,Color.white,true);remaining.alignment=TextAlignmentOptions.MidlineRight;
                y+=62;
            }
            var license=State.actions.FirstOrDefault(a=>a.id=="license");
            if(license!=null&&discount!=null){
                var button=OptionButton(dock,"intent:license",12,y,uiWidth-24,62,"Ivory",()=>Submit("license"),CanAct&&animation==null);
                Symbol(button.transform,"License talisman",1,1,12,15,32,Color.white);
                Label(button.transform,"符札许可",52,4,uiWidth-230,22,16,Ink,true);
                var paid=Label(button.transform,"实付 "+discount.bill.paid+" 币",uiWidth-172,4,136,24,16,Red,true);paid.alignment=TextAlignmentOptions.MidlineRight;
                Label(button.transform,"1张符札 · "+discount.power+"灵力",52,32,uiWidth-210,21,13,Muted,true);
                var remaining=Label(button.transform,"余 "+discount.bill.after+" 币",uiWidth-140,32,104,21,13,Ink,true);remaining.alignment=TextAlignmentOptions.MidlineRight;
                y+=68;
            }
            var pass=State.actions.FirstOrDefault(a=>a.id=="pass");
            if(pass!=null){
                var button=OptionButton(dock,"intent:pass",12,y,uiWidth-24,54,"Indigo",()=>Submit("pass"),CanAct&&animation==null);
                Symbol(button.transform,"Pass onward",1,0,13,13,28,Gold);
                Label(button.transform,"暂不购入",52,2,uiWidth-183,22,16,Paper,true);
                var retained=Label(button.transform,"保留 "+State.seats[State.seat].cash+" 币",52,24,uiWidth-86,21,14,Gold,true);retained.alignment=TextAlignmentOptions.MidlineLeft;
            }
        }
        void RoutePanel()
        {
            Label(dock,"选择接下来的路线",12,10,uiWidth-24,34,21,Ink,true);float y=49;
            foreach(var action in State.actions){
                var q=Quote(action.id);string id=action.id;
                var option=Button(dock,"preview:"+id,(id=="main"?"主路":"支路")+" → "+q?.place+"\n<size=14>途中付 "+q?.bill.paid+" 币"+(string.IsNullOrEmpty(q?.errand)?"":" · "+q.errand)+"</size>",12,y,uiWidth-24,60,()=>{selectedRoute=id;world.PreviewBranch(id);Render();},selectedRoute==id,CanAct);
                Fill(option.transform,"Route colour",5,6,5,48,id=="main"?new Color32(185,87,32,255):new Color32(25,115,121,255));
                y+=68;
            }
            Button(dock,"intent:route-confirm","确认"+(selectedRoute=="main"?"主路":selectedRoute=="short"?"支路":"路线"),12,193,uiWidth-24,50,()=>Submit(selectedRoute),true,CanAct&&selectedRoute.Length>0);
        }
        static readonly string[] SkillSummary={"梦想封印 · 2灵力 · 免除负面事件或追讨","时间停止 · 2灵力 · 调整骰点","二刀流 · 2灵力 · 减免60%通行费","隙间 · 2灵力 · 指定前方1至4格"};
        static int CardColumn(string card)=>card==QuickMatch.Wind?0:card==QuickMatch.License?1:card==QuickMatch.Charm?2:3;
        void PrivatePanel()
        {
            string[] tabs={"cards","skills","shops","settings"},labels={"符卡","技能","商铺","设置"};float tab=(uiWidth-24)/4;
            for(int i=0;i<4;i++){string id=tabs[i];Button(dock,"tab:"+id,labels[i],12+i*tab,8,tab-3,48,()=>{panel=id;Render();},panel==id);}
            Button(dock,"close","收起",uiWidth-76,dockHeight-55,64,48,()=>{panel="";Render();});
            var area=Fill(dock,"Private scroll",12,61,uiWidth-24,dockHeight-124,Color.clear).rectTransform;area.GetComponent<Image>().raycastTarget=true;area.gameObject.AddComponent<RectMask2D>();
            var scroll=area.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=area;
            var content=Rect(area,"Contents",0,0,uiWidth-24,400);scroll.content=content;float y=0;
            if(panel!="settings"){
                var options=State.actions.Where(a=>panel=="shops"?a.id.StartsWith("invest:",StringComparison.Ordinal):panel=="skills"?new[]{"reimu","youmu","plus","minus"}.Contains(a.id)||a.id.StartsWith("gap:",StringComparison.Ordinal):a.id=="wind"||a.id.StartsWith("demand:",StringComparison.Ordinal)||a.id.StartsWith("spark:",StringComparison.Ordinal));
                foreach(var action in options){var choice=action;Button(content,"intent:"+action.id,action.label,0,y,uiWidth-24,52,()=>Submit(choice.id),true,CanAct);y+=60;}
            }
            if(panel=="cards"){
                foreach(string card in State.hand){
                    Symbol(content,"Card seal",1,CardColumn(card),0,y+1,31);
                    Label(content,card,38,y,uiWidth-62,32,19,Ink,true);y+=34;
                    Label(content,QuickMatch.CardText(card,true),0,y,uiWidth-24,56,15,Muted);y+=60;
                }
                if(State.hand.Length==0){Label(content,"暂无符卡",0,y,uiWidth-24,28,17,Muted);y+=32;}
            }else if(panel=="skills"){
                int hero=Mathf.Max(0,Array.IndexOf(heroes,State.seats[State.seat].character));
                Label(content,SkillSummary[hero]+"\n灵力 "+State.seats[State.seat].power+" · 可用轮次 "+snapshot.skillReadyRound,0,y,uiWidth-24,75,17,Ink,true);y+=80;
            }else if(panel=="shops"){
                foreach(var n in snapshot.board.Where(n=>n.owner==State.seat)){
                    var shop=n;Button(content,"inspect:"+n.id,n.name+" · "+n.level+"级",0,y,uiWidth-24,48,()=>world.InspectRegion(new Vector3(shop.x,0,shop.z),10));y+=56;
                }
                if(y==0){Label(content,"尚未拥有商铺",0,0,uiWidth-24,28,17,Muted);y=36;}
            }else {
                Setting(content,"Reduced motion","减少动态效果",0,reduced,value=>{reduced=value;world.ReducedMotion=reduced;PlayerPrefs.SetInt("stage-web-reduced",reduced?1:0);CancelAnimation();SyncWorld();});
                Setting(content,"Sound","声音",62,!silent,value=>silent=!value);y=122;
            }
            if(panel!="settings"){
                Label(content,CanAct?"仅显示当前合法使用方式":"当前不是使用时机",0,y,uiWidth-24,28,15,Muted);y+=32;
            }
            content.sizeDelta=new Vector2(uiWidth-24,Mathf.Max(area.rect.height,y));
        }
        void FinalPanel()
        {
            Label(dock,"十二轮 · 巡游结算",12,10,uiWidth-24,30,23,Ink,true);float y=52;
            foreach(var seat in State.seats.OrderBy(s=>s.rank)){
                int hero=Mathf.Max(0,Array.IndexOf(heroes,seat.character));
                Fill(dock,"Rank colour",12,y,4,49,seat.rank==1?Gold:SeatTints[seat.seat]);
                var face=Fill(dock,"Rank portrait",20,y,54,46,Color.white);face.sprite=PortraitCrop(Art.Portraits[artIds[hero]]);face.preserveAspect=true;
                Label(dock,seat.rank+"  "+shortNames[hero]+(seat.seat==State.seat?" · 我":"")+"  "+seat.score+" 分",78,y,uiWidth-86,28,18,seat.rank==1?Red:Ink,true);y+=29;
                var score=snapshot.scores.FirstOrDefault(s=>s.seat==seat.seat);Label(dock,"现金 "+seat.cash+" · 商铺 "+score?.assets+" · 名望 "+score?.fame,78,y,uiWidth-86,23,13,Muted);y+=27;
            }
        }
    }
}
