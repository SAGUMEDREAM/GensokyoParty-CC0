// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Domain;

namespace GP.Session
{
    public sealed class QuickSeat
    {
        public string Character { get; internal set; }="";
        public int Node { get; internal set; }
        internal Wallet Wallet=new Wallet(1000,0);
        public int Cash=>Wallet.Cash;
        public int Debt=>Wallet.Debt;
        public int Power { get; internal set; }=2;
        public int Fame { get; internal set; }
        public readonly List<string> Hand=new List<string>(3);
        public int ReadyRound { get; internal set; }
    }

    public sealed class QuickOption
    {
        public readonly string Id,Label;
        internal QuickOption(string id,string label){Id=id;Label=label;}
    }

    // Local authority. Host supplies monotonic elapsed ms; phase changes never extend a seat's deadline.
    public sealed partial class QuickMatch
    {
        public const string Ruleset="tho-quick36-rules-v1.3";
        public const long BudgetMs=24000;
        public const string Wind="疾风符",License="商业许可",Charm="通行护符",Spark="极限火花";
        static readonly string[] Cards={Wind,License,Charm,Spark};
        static readonly string[] Characters={"reimu","sakuya","youmu","yukari"};
        static readonly string[] Events={"神社赛钱箱","西行妖盛开","文文新闻","永远亭义诊","河童发明","幽幽子食欲"};
        public bool GrandTour { get; }
        public QuickNode[] Board => GrandTour ? GrandTourBoard.Nodes : QuickBoard.Nodes;
        bool legacyTour;
        bool ExpandedTour => GrandTour && !legacyTour;
        readonly HashSet<int> discoveredNodes=new HashSet<int>();
        readonly HashSet<string> discoveredInteractions=new HashSet<string>();
        public IReadOnlyCollection<int> DiscoveredNodes => discoveredNodes;
        public IReadOnlyCollection<string> DiscoveredInteractions => discoveredInteractions;
        readonly int[] enteredOnTurn = { -1, -1, -1, -1 };
        bool CanReturn => GrandTour && N >= GrandTourBoard.Underground && Turn >= enteredOnTurn[ActiveSeat] + 8;
        readonly List<string> deck=new List<string>(),discard=new List<string>(),events=new List<string>();
        readonly int[] paid, upgradePaid, frozenRound;
        readonly bool[] contribution=new bool[4];
        readonly bool shortcuts;
        DeterministicRandom random;
        bool activeUsed,wind,passFeePaid;
        int GapCost=>Stage?2:3;
        public int TollPayments { get; private set; }
        public int TollRevenue { get; private set; }
        string pendingCard="",pendingEvent="";
        long lastTime;
        public QuickSeat[] Seats { get; }=new QuickSeat[4];
        public int[] Owners { get; }
        public int[] Levels { get; }
        public bool[] ShortcutOpen=>Enumerable.Repeat(shortcuts, GrandTour ? 8 : 3).ToArray();
        public int RawDice { get; private set; }
        public int DiceBonus=>Stage?0:2;
        public int Steps { get; private set; }
        public int Remaining { get; private set; }
        public int Turn { get; private set; }
        public int RoundLimit { get; }
        public int TotalTurns=>RoundLimit*Seats.Length;
        public int ActiveSeat=>Math.Min(Turn,TotalTurns-1)%Seats.Length;
        public int Round=>Math.Min(Turn/Seats.Length+1,RoundLimit);
        public bool Mist=>Round==2 && (!Stage || !mistResolved) && (!GrandTour || incidentType==0);
        public int MistContributions=>contribution.Count(v=>v);
        public long DeadlineMs { get; private set; }
        public long Revision { get; private set; }
        public string Phase { get; private set; }="roll";
        public bool Finished=>Phase=="result";
        public string Message { get; private set; }="";
        public List<int> Path { get; }=new List<int>();
        public int Purchases { get; private set; }
        public int Upgrades { get; private set; }
        public int RentPayments { get; private set; }
        public string LastEvent { get; private set; }="";
        QuickSeat S=>Seats[ActiveSeat];
        int N=>S.Node;

        public QuickMatch(int seed,string[] characters,long nowMs,bool shortcutsOpen=true)
            : this(seed,characters,nowMs,5,shortcutsOpen) { }

        public QuickMatch(int seed,string[] characters,long nowMs,int roundLimit,bool shortcutsOpen=true,bool grandTour=false,bool stage=false)
        {
            Stage=stage;
            if(stage&&grandTour)throw new ArgumentException("Stage uses Quick36.");
            GrandTour = grandTour;
            if (grandTour) discoveredNodes.Add(0);
            int count = Board.Length;
            Owners = Enumerable.Repeat(-1,count).ToArray(); Levels = new int[count];
            paid = new int[count]; upgradePaid = new int[count]; frozenRound = new int[count];
            if(stage ? roundLimit!=12 : grandTour ? roundLimit!=12 && roundLimit!=16 && roundLimit!=20 : roundLimit!=5&&roundLimit!=8&&roundLimit!=10)
                throw new ArgumentOutOfRangeException(nameof(roundLimit),"Unsupported round limit for this map.");
            RoundLimit=roundLimit;
            if(nowMs<0||nowMs>long.MaxValue-BudgetMs) throw new ArgumentOutOfRangeException(nameof(nowMs));
            if(characters==null||characters.Length!=4||characters.Any(c=>!Characters.Contains(c))) throw new ArgumentException("Select four Quick36 characters.");
            byte[] bytes=new byte[32];
            for(int i=0;i<4;i++)bytes[i]=(byte)(seed>>(i*8));
            random=new DeterministicRandom(bytes);
            incidentType=(int)((uint)seed%3);tourSeed=seed;
            shortcuts=shortcutsOpen;
            var initial=Cards.ToList();
            Shuffle(initial);
            deck.AddRange(Cards);
            Shuffle(deck);
            for(int i=0;i<4;i++){
                Seats[i]=new QuickSeat{Character=characters[i]};
                Seats[i].Hand.Add(initial[i]);
            }
            if(Stage)SetupStageDeck();
            Begin(nowMs);
            Message=Stage ? "舞台大富翁 · "+RoundLimit+"轮" : GrandTour ? "幻想乡大巡游 · "+RoundLimit+"轮" : "博丽神社出发 · "+(RoundLimit==5?"五":RoundLimit==8?"八":"十")+"轮巡游";
        }
        int DrawInt(int bound){var d=random.DrawBounded(bound);random=d.Next;return (int)d.Value;}
        void Shuffle(List<string> list){
            for(int i=list.Count-1;i>0;i--){int j=DrawInt(i+1);string temp=list[j];list[j]=list[i];list[i]=temp;}
        }
        static string Pop(List<string> list){int i=list.Count-1;string result=list[i];list.RemoveAt(i);return result;}
        public static string CardText(string card,bool stage=false){
            if(stage)switch(card){
                case Wind:return "1P · 掷骰后 · 重掷一次，以新点数为准";
                case License:return "1P · 购买时 · 本次地价减免 30%，资产仍按原价计";
                case Charm:return "2P · 付款前 · 本次租金减免 60%";
                case Demand:return "0P · 掷骰前 · 向对手追讨60币，末位除外，占主动机会";
                case Spark:return "3P · 掷骰前 · 一处对手店铺本轮停租，并降一级";
            }
            switch(card){
                case Wind:return "1P · 掷骰前 · 原骰 +1，最高 6";
                case License:return "1P · 购买时 · 本次地价减免 10%";
                case Charm:return "2P · 付款前 · 本次租金减免 30%";
                case Demand:return "0P · 掷骰前 · 向对手追讨60币，占主动机会";
                case Barrier:return "0P · 被追讨时 · 应付60→30币，占本次防御";
                case Spark:return "3P · 掷骰前 · 指定一处非己方地产本轮停收租金";
                default:return "";
            }
        }
        void Begin(long now){
            Phase="roll";lastTime=now;DeadlineMs=now+BudgetMs;
            if(Stage)StageBegin();
            S.Wallet=S.Wallet.Credit(Stage?StageIncome():100); S.Power=Math.Min(5,S.Power+1);
            activeUsed=false;wind=false;passFeePaid=false;
        }
        void End(long now){
            if(Stage){StageEnd(now);return;}
            Turn++;
            if(Turn==TotalTurns){Phase="result";return;}
            Begin(now);
            if(GrandTour && incidentType!=0){
                if(Turn==8)Note(IncidentName+"异变开始 · 调查点额外名望");
                if(Turn==16 && IncidentProgress<3)Note(IncidentName+"异变到期");
                return;
            }
            if(Turn==4)Note("红雾异变！本轮红魔馆租金 +25%");
            if(Turn==8)Note("红雾散去");
        }
        void Note(string text){Message+=Message.Length==0?text:" · "+text;}
        bool Skill(string character,int cost)=>S.Character==character&&S.Power>=cost&&Round>=S.ReadyRound;
        bool Has(string card,int cost)=>S.Power>=cost&&S.Hand.Contains(card);
        int PurchaseCost(int node,bool license)=>Board[node].Price-(license?Board[node].Price*(Stage?30:10)/100:0);
        void UseSkill(int cost,string name){S.Power-=cost;S.ReadyRound=Round+2;Note(name+" −"+cost+"P");}
        void UseCard(string card,int cost){S.Power-=cost;S.Hand.Remove(card);discard.Add(card);Note(card+" −"+cost+"P");}
        int Forward(int start,int count){while(count-->0)start=Board[start].Next;return start;}
        int AfterRoute(bool shortcut)=>Forward(shortcut?Board[N].Shortcut:Board[N].Next,Remaining-1);
        public int Rent(int node)=>RentAtLevel(node,Levels[node]);
        public int RentAtLevel(int node,int level){
            int owner=Owners[node];
            if(owner<0||frozenRound[node]==Round)return 0;
            var tile=Board[node];
            bool pair=(GrandTour||tile.Id[0]!='N')&&Board.Where(t=>t.Price>0&&t.Region==tile.Region&&(GrandTour||t.Id[0]!='N')).All(t=>Owners[Array.IndexOf(Board,t)]==owner);
            return Math.Min(125*RentHalves,SiteRent(node)*level*(pair?5:4)*(Mist&&(tile.Region=="scarlet-mansion" || tile.Region=="雾之湖与红魔馆")?5:4)/16);
        }
        // Only intermediate stops count. A single market can collect per player's turn.
        public int PassFee(int node)
        {
            if(Owners[node]<0||frozenRound[node]==Round)return 0;
            return FeeAtLevel(Levels[node]);
        }
        public static int FeeAtLevel(int level)=>level==1?10:level==2?30:40;
        int FirstFee(bool shortcut)
        {
            if(passFeePaid)return 0;
            int at=N;
            for(int step=1;step<Remaining;step++){
                at=step==1&&shortcut?Board[at].Shortcut:Board[at].Next;
                if(Owners[at]!=ActiveSeat&&PassFee(at)>0)return PassFee(at);
            }
            return 0;
        }
        string RouteForecast(bool shortcut)
        {
            int fee=FirstFee(shortcut);
            if(Stage){
                string payer="途中免费";int at=N;
                if(fee>0)for(int step=1;step<Remaining;step++){
                    at=step==1&&shortcut?Board[at].Shortcut:Board[at].Next;
                    if(Owners[at]!=ActiveSeat&&PassFee(at)>0){payer="途中向"+(char)(65+Owners[at])+"席支付"+fee+"币";break;}
                }
                int landing=AfterRoute(shortcut);var tile=Board[landing];
                string errand=RouteErrand(shortcut);
                string reward=errand.Length>0?"；"+errand:Round==2&&!contribution[ActiveSeat]&&(tile.Kind=="fame"||tile.Region=="scarlet-mansion")?"；有效红雾贡献+1名望"+(MistContributions==1?"，解决后贡献者各+50币":""):"";
                return RouteLabel(landing)+"；"+payer+reward+"（后续岔路按主路预估）";
            }
            return RouteLabel(AfterRoute(shortcut))+(fee>0?" · 途中 −"+fee+"币":"");
        }
        int Traffic(int node)
        {
            int visitors=0;
            for(int i=0;i<Seats.Length;i++){
                if(i==ActiveSeat||(Round==RoundLimit&&i<ActiveSeat))continue;
                int distance=(node-Seats[i].Node+Board.Length)%Board.Length;
                if(GrandTour){
                    if(Enumerable.Range(1,8).Any(d=>Forward(Seats[i].Node,d)==node))visitors++;
                }else if(distance>=1&&distance<=8)visitors++;
            }
            return visitors;
        }
        int SuggestedInvestment()
        {
            int best=-1,value=int.MinValue;
            for(int i=0;i<Board.Length;i++){
                if(Owners[i]!=ActiveSeat||Levels[i]>=3||Stage&&upgradedThisTurn[i])continue;
                int cost=InvestmentCost(i);
                if(!S.Wallet.CanSpend(cost))continue;
                int potential=Traffic(i)*(Levels[i]==1?20:10)-cost/4;
                if(potential>value){best=i;value=potential;}
            }
            return best;
        }
        void Upgrade(int node)
        {
            int cost=InvestmentCost(node);
            if(Stage)upgradedThisTurn[node]=true;
            workshopVoucher[ActiveSeat]=false;
            S.Wallet=S.Wallet.Spend(cost);Levels[node]++;upgradePaid[node]+=cost;Upgrades++;
            Note(Board[node].Name+"升至 Lv."+Levels[node]+" −"+cost+"币");
        }
        string RouteLabel(int landing)
        {
            var tile=Board[landing];
            if(tile.Price==0){
                string action=tile.Kind=="event"?"随机事件":tile.Kind=="draw"?"抽符卡":tile.Kind=="fame"?"调查 +1 名望":tile.Kind=="power"?"恢复灵力":"经过";
                return tile.Name+" · "+action;
            }
            if(Owners[landing]<0)return tile.Name+" · 无主 "+tile.Price+" 币";
            return tile.Name+(Owners[landing]==ActiveSeat?" · 自有":" · "+(char)('A'+Owners[landing])+" 席收租 "+Rent(landing));
        }
        IReadOnlyList<QuickOption> BuildOptions(){
            var list=new List<QuickOption>();
            if(Finished)return list;
            void Add(string id,string label)=>list.Add(new QuickOption(id,label));
            var tile=Board[N];
            switch(Phase){
                case "gateway": Add("enter","前往"+(N==GrandTourBoard.NetherGateway?"冥界":"旧地狱")+" · 本回合结束");Add("pass",Remaining>0?"继续前进 · "+Remaining+"步":"留在地表");break;
                case "commission": CommissionOptions(Add);break;
                case "response":
                    var responder=Seats[responseSeat];
                    if(!defended[responseSeat]){
                        if(responder.Character=="reimu"&&responder.Power>=2&&Round>=responder.ReadyRound)Add("reimu","梦想封印 · 2P  免付");
                        if(responder.Hand.Contains(Barrier))Add("barrier","折半结界 · 0P  应付30币");
                        else if(responder.Power>=2)Add("spirit","灵力抵挡 · 2P  应付30币");
                    }
                    Add("pay","直接支付60币");break;
                case "roll":
                    if(Stage)StageOptions(Add);
                    Add("roll",Stage?"掷骰  D6":"掷骰  D6 + 2");
                    if(CanReturn)Add("return","返回地表 · 消耗本回合");
                    if(activeUsed)break;
                    int investment=SuggestedInvestment();
                    if(!Stage&&investment>=0)Add("invest:"+investment,"扩建"+Board[investment].Name+" · "+InvestmentCost(investment)+"币 → Lv."+(Levels[investment]+1));
                    if(!Stage&&Has(Wind,1))Add("wind","疾风符 · 1P  骰点 +1");
                    if(Skill("yukari",GapCost))for(int d=1;d<=4;d++)Add("gap:"+d,"隙间 · "+GapCost+"P  "+d+"步至"+Board[Forward(N,d)].Name);
                    if(Has(Spark,3))for(int i=0;i<Board.Length;i++)
                        if(Board[i].Price>0&&(!Stage||Owners[i]>=0)&&Owners[i]!=ActiveSeat&&frozenRound[i]!=Round)
                            Add("spark:"+i,"极限火花 · 3P  停收"+Board[i].Name+"租金"+(Stage&&Levels[i]>1?"，降至 Lv."+(Levels[i]-1):""));
                    break;
                case "dice":
                    Add("dice","保持原骰  → "+Board[Forward(N,RawDice+DiceBonus)].Name);
                    if(Stage&&Has(Wind,1))Add("reroll","疾风符 · 1P  重掷一次");
                    if(Stage&&!Skill("sakuya",2))break;
                    if(RawDice<6)Add("plus","时停 · 2P  +1 → "+Board[Forward(N,RawDice+DiceBonus+1)].Name);
                    if(RawDice>1)Add("minus","时停 · 2P  −1 → "+Board[Forward(N,RawDice+DiceBonus-1)].Name);
                    break;
                case "route":
                    Add("main","主路 → "+RouteForecast(false));
                    Add("short",(GrandTour?"支路 → ":"捷径 → ")+RouteForecast(true));
                    if(ExpandedTour)foreach(var site in VisitSites())
                        Add("visit:"+site,"专程到访 · "+Board[site].Name);
                    break;
                case "buy":
                    if(S.Wallet.CanSpend(tile.Price))Add("buy","购入  "+tile.Price+" 币"+(Stage?" · 现金 "+S.Cash+"→"+(S.Cash-tile.Price):""));
                    int discounted=PurchaseCost(N,true);
                    if(!activeUsed&&Has(License,1)&&S.Wallet.CanSpend(discounted))Add("license","商业许可 · 1P  购入 "+discounted+" 币"+(Stage?" · 现金 "+S.Cash+"→"+(S.Cash-discounted):""));
                    Add("pass","放弃购买");
                    break;
                case "upgrade":
                    int cost=InvestmentCost(N);
                    if((!Stage||!upgradedThisTurn[N])&&S.Wallet.CanSpend(cost))Add("upgrade","升级至 Lv."+ (Levels[N]+1)+"  "+cost+" 币"+(Stage?" · 现金 "+S.Cash+"→"+(S.Cash-cost)+"；租金 "+Rent(N)+"→"+RentAtLevel(N,Levels[N]+1)+"；路费 "+PassFee(N)+"→"+FeeAtLevel(Levels[N]+1):""));
                    Add("pass","离开");
                    break;
                case "rent":
                    int rent=Rent(N);
                    if((!Stage||!defended[ActiveSeat])&&Skill("youmu",2))Add("youmu","二刀流 · 2P  支付 "+(rent-rent*RentCut("youmu")/100)+" 币");
                    if((!Stage||!defended[ActiveSeat])&&Has(Charm,2))Add("charm","通行护符 · 2P  支付 "+(rent-rent*RentCut("charm")/100)+" 币");
                    Add("pass","支付租金  "+rent+" 币");
                    break;
                case "event":
                    if(pendingEvent==Events[0]&&S.Wallet.CanSpend(50))Add("donate",Stage?"赛钱 50 币  →  +1 名望、+2 灵力":"赛钱 50 币  →  +1 名望");
                    if(pendingEvent!=Events[0]&&(!Stage||!defended[ActiveSeat])&&Skill("reimu",2))Add("reimu","梦想封印 · 2P  免除 "+Math.Min(50,S.Cash)+" 币损失");
                    Add("pass",pendingEvent==Events[0]?"略过赛钱":"接受损失  −"+Math.Min(50,S.Cash)+" 币");
                    break;
                case "draw":
                    for(int i=0;i<S.Hand.Count;i++)Add("replace:"+i,"以"+pendingCard+"替换"+S.Hand[i]);
                    Add("pass","放弃"+pendingCard);
                    break;
            }
            return list;
        }
        public IReadOnlyList<QuickOption> Options=>BuildOptions();
        public bool Act(string id,long nowMs)
        {
            if(nowMs<lastTime||nowMs>=DeadlineMs-(Stage&&Phase=="response"?0:2000)||!Options.Any(o=>o.Id==id))return false;
            Path.Clear();Message="";LastEvent="";lastTime=nowMs;
            RecordTourInput(id,nowMs); Execute(id,nowMs);Revision++;return true;
        }
        public void Timeout(long nowMs)
        {
            if(Stage&&Phase=="response"){if(nowMs>=DeadlineMs){lastTime=nowMs;Path.Clear();Message="应答超时";Execute("pay",nowMs);Revision++;}return;}
            if(Finished||nowMs<lastTime||nowMs>long.MaxValue-BudgetMs||nowMs<DeadlineMs-2000)return;
            RecordTourInput("timeout",nowMs);
            int turn=Turn;
            Path.Clear();Message="超时托管";LastEvent="";lastTime=nowMs;
            while(Turn==turn&&!Finished&&Phase!="response"){
                string id=Phase=="roll"?"roll":Phase=="dice"?"dice":Phase=="route"?"main":"pass";
                Execute(id,nowMs);
            }
            Revision++;
        }
        void Execute(string id,long now){
            if(Stage&&ExecuteStage(id,now))return;
            int arg=id.Contains(":")?int.Parse(id.Substring(id.IndexOf(':')+1),System.Globalization.CultureInfo.InvariantCulture):0;
            if(GrandTour){
                discoveredInteractions.Add("hero:"+S.Character);
                if(IncidentActive)discoveredInteractions.Add("incident:"+IncidentName);
            }
            if(id.StartsWith("visit:",StringComparison.Ordinal)){
                int branch=Board[N].Shortcut, at=branch;
                bool viaBranch=false;
                for(int d=1;d<=Remaining;d++,at=Board[at].Next)if(at==arg){viaBranch=true;break;}
                at=viaBranch?branch:Board[N].Next;
                int distance=1;
                while(at!=arg){at=Board[at].Next;distance++;}
                Remaining=distance;
                Walk(now,viaBranch,true,true);return;
            }
            if(Phase=="gateway" && id=="pass" && Remaining>0){Walk(now,false,false,true);return;}
            if(Phase=="commission"){ResolveCommission(id,arg,now);return;}
            if(id.StartsWith("gap:",StringComparison.Ordinal)){
                UseSkill(GapCost,"隙间");activeUsed=true;RawDice=0;Steps=Remaining=arg;
                Walk(now,false,true);return;
            }
            if(id.StartsWith("invest:",StringComparison.Ordinal)){
                Upgrade(arg);activeUsed=true;return;
            }
            if(id.StartsWith("spark:",StringComparison.Ordinal)){
                UseCard(Spark,3);activeUsed=true;frozenRound[arg]=Round;Note(Board[arg].Name+"本轮停收");
                // The owner's spending stays on the books: writing it off made expanding a losing move.
                if(Stage&&Levels[arg]>1){Levels[arg]--;Note("降至 Lv."+Levels[arg]);}
                return;
            }
            if(id.StartsWith("replace:",StringComparison.Ordinal)){
                discard.Add(S.Hand[arg]);S.Hand[arg]=pendingCard;Note(Stage?"更换一张私有符卡":"收入"+pendingCard);pendingCard="";End(now);return;
            }
            switch(id){
                case "enter":
                    enteredOnTurn[ActiveSeat]=Turn; S.Node=N==GrandTourBoard.NetherGateway?GrandTourBoard.Netherworld:GrandTourBoard.Underground; Remaining=0; discoveredNodes.Add(N);
                    Note("抵达"+Board[N].Region+" · "+Board[N].Name);End(now);return;
                case "return":
                    S.Node=N>=GrandTourBoard.Netherworld?GrandTourBoard.NetherGateway:GrandTourBoard.Gateway; enteredOnTurn[ActiveSeat]=-1;
                    Note("返回地表 · "+Board[N].Name);End(now);return;
                case "wind":UseCard(Wind,1);wind=activeUsed=true;return;
                case "roll":
                    RawDice=DrawInt(6)+1;Note("原骰 "+RawDice);
                    if(!activeUsed&&(Skill("sakuya",2)||Stage&&Has(Wind,1))){Phase="dice";Steps=Remaining=RawDice+DiceBonus;return;}
                    StartWalk(wind?1:0,now);return;
                case "plus":case "minus":UseSkill(2,"时停");activeUsed=true;StartWalk(id=="plus"?1:-1,now);return;
                case "reroll":
                    UseCard(Wind,1);activeUsed=true;RawDice=DrawInt(6)+1;Note("重掷 "+RawDice);StartWalk(0,now);return;
                case "dice":StartWalk(0,now);return;
                case "main":case "short":Walk(now,id=="short",false,true);return;
                case "buy":case "license":
                    int cost=PurchaseCost(N,id=="license");
                    if(id=="license"){UseCard(License,1);if(Stage)activeUsed=true;}
                    S.Wallet=S.Wallet.Spend(cost);Owners[N]=ActiveSeat;Levels[N]=1;paid[N]=Stage?Board[N].Price:cost;if(Stage)acquired[N]=++purchaseOrder;Purchases++;
                    Note("购入"+Board[N].Name+" −"+cost+"币");break;
                case "upgrade":
                    Upgrade(N);break;
                case "youmu":case "charm":
                    int rent=Rent(N);
                    if(Stage){defended[ActiveSeat]=true;Defenses++;}
                    if(id=="youmu")UseSkill(2,"二刀流");else UseCard(Charm,2);
                    Pay(rent-rent*RentCut(id)/100);break;
                case "reimu":if(Stage){defended[ActiveSeat]=true;Defenses++;}UseSkill(2,"梦想封印");Note("取消"+pendingEvent+"的损失");break;
                case "donate":S.Wallet=S.Wallet.Spend(50);S.Fame++;Note("神社赛钱 −50币 / +1名望");
                    if(Stage&&S.Power<5){int blessing=Math.Min(2,5-S.Power);S.Power+=blessing;Note("+"+blessing+"P");}
                    break;
                case "pass":
                    if(Phase=="rent")Pay(Rent(N));
                    else if(Phase=="event"&&pendingEvent!=Events[0])Lose();
                    else if(Phase=="draw"){discard.Add(pendingCard);pendingCard="";Note("放弃新牌");}
                    else Note("略过");break;
                default:throw new InvalidOperationException("Unknown action "+id);
            }
            End(now);
        }
        void StartWalk(int modifier,long now){
            Steps=Remaining=Math.Min(6,Math.Max(1,RawDice+modifier))+DiceBonus;
            Note(Stage?RawDice+(modifier==0?"":modifier>0?" +1":" −1")+" → "+Steps+" 步":(Steps-2)+" + 2 = "+Steps+" 步");
            Walk(now,false,false);
        }
        void Walk(long now,bool shortFirst,bool locked,bool selected=false)
        {
            while(Remaining>0){
                var node=Board[N];
                if(!selected&&!locked&&shortcuts&&node.Shortcut>=0){Phase="route";Note("选择路线 · 余 "+Remaining+" 步");return;}
                int dest=shortFirst?node.Shortcut:node.Next;
                var graph=GrandTour ? GrandTourBoard.Graph : QuickBoard.Graph;
                var step=graph.Step(node.Id,Remaining,"e"+node.Id+"_"+Board[dest].Id,shortcuts);
                if(!step.Accepted)throw new InvalidOperationException(step.Rejection.ToString());
                S.Node=dest;Remaining=step.RemainingSteps;Path.Add(dest);
                if(Remaining>0&&!passFeePaid&&Owners[dest]!=ActiveSeat&&PassFee(dest)>0){
                    int fee=PassFee(dest);
                    if(Stage){passFeePaid=true;TollPayments++;int got=StageTransfer(ActiveSeat,Owners[dest],fee,Board[dest].Name+"过店费");TollRevenue+=got;if(Eliminated(ActiveSeat)||Finished){Remaining=0;if(!Finished)End(now);return;}}
                    else { S.Wallet=S.Wallet.PayRent(fee);
                    var merchant=Seats[Owners[dest]];
                    merchant.Wallet=merchant.Wallet.Credit(fee);
                    passFeePaid=true;TollPayments++;TollRevenue+=fee;
                    Note(Board[dest].Name+"过店费 "+fee+"币 → "+(char)('A'+Owners[dest])+"席");}
                }
                if(Stage&&Remaining>0)StageWaypoint(dest);
                if(ExpandedTour && Remaining>0 && IsTravelGate(dest)){
                    discoveredNodes.Add(dest);Phase="gateway";Note(Board[dest].Name+" · 经过可入境");return;
                }
                selected=false;shortFirst=false;
            }
            Land(now);
        }
        void Pay(int due){
            if(Stage){RentPayments++;StageTransfer(ActiveSeat,Owners[N],due,Board[N].Name+"落点租金");return;}
            S.Wallet=S.Wallet.PayRent(due);
            var landlord=Seats[Owners[N]];landlord.Wallet=landlord.Wallet.Credit(due);
            RentPayments++;Note("支付"+Board[N].Name+"租金 "+due+"币");
        }
        void Lose(){
            int amount=Math.Min(50,S.Cash);
            if(amount>0)S.Wallet=S.Wallet.Spend(amount);
            Note(pendingEvent+" −"+amount+"币");
        }
        void Land(long now)
        {
            var tile=Board[N];Note(tile.Name);
            if(GrandTour)discoveredNodes.Add(N);
            bool investigate=tile.Kind=="fame";
            if(investigate){S.Fame++;Note("+1 名望");}
            if((Stage?Round==2:Mist)&&!contribution[ActiveSeat]&&(investigate||tile.Region=="scarlet-mansion"||tile.Region=="雾之湖与红魔馆")){
                contribution[ActiveSeat]=true;if(Stage||!investigate){S.Fame++;if(Stage)Note("有效贡献 +1名望");}
                Note("红雾调查 "+MistContributions+"/2");
                if(MistContributions==2){
                    if(Stage)mistResolved=true;
                    for(int i=0;i<4;i++)if(contribution[i]&&(!Stage||!Eliminated(i)))Seats[i].Wallet=Seats[i].Wallet.Credit(50);
                    Note("异变解决 · 贡献者各 +50币");
                }
            }
            TourIncidentLanding(tile);
            if(OpenCommission(tile))return;
            ResolveTile(now,tile);
        }
        void ResolveTile(long now,QuickNode tile){
            switch(tile.Kind){
                case "property":
                    if(Owners[N]<0){Phase="buy";return;}
                    if(Owners[N]==ActiveSeat){if(Levels[N]<3&&(!Stage||!upgradedThisTurn[N])){Phase="upgrade";return;}break;}
                    int due=Rent(N);
                    if(due==0){Note("本轮停收租金");break;}
                    if(Skill("youmu",2)||Has(Charm,2)){Phase="rent";Note("应付 "+due+" 币");return;}
                    Pay(due);break;
                case "gate":
                    if(IsTravelGate(N)){Phase="gateway";Note(Board[N].Name+"开启");return;}
                    if(N<GrandTourBoard.Underground){S.Fame++;Note("境界未开放 · 本地调查 +1名望");}
                    break;
                case "start":case "power":
                    int gain=Math.Min(5-S.Power,tile.Kind=="start"?1:2);S.Power+=gain;Note("+"+gain+"P");break;
                case "event":Event(now);return;
                case "draw":DrawCard(now);return;
            }
            End(now);
        }
        void Event(long now)
        {
            if(events.Count==0){events.AddRange(Events);Shuffle(events);}
            LastEvent=pendingEvent=Pop(events);if(GrandTour)discoveredInteractions.Add("event:"+pendingEvent);Note(pendingEvent);
            if(pendingEvent==Events[0]){Phase="event";return;}
            if(pendingEvent==Events[1]){S.Fame++;Note("+1 名望");}
            if(pendingEvent==Events[2]){DrawCard(now);return;}
            if(pendingEvent==Events[3]){int gain=Math.Min(2,5-S.Power);S.Power+=gain;Note("+"+gain+"P");}
            if(pendingEvent==Events[4]||pendingEvent==Events[5]){
                if(pendingEvent==Events[4]&&DrawInt(2)==0){S.Wallet=S.Wallet.Credit(100);Note("+100 币");}
                else if(S.Cash>0&&Skill("reimu",2)){Phase="event";Note("即将扣除 "+Math.Min(50,S.Cash)+" 币");return;}
                else Lose();
            }
            End(now);
        }
        void DrawCard(long now)
        {
            if(deck.Count==0){deck.AddRange(discard);discard.Clear();Shuffle(deck);}
            if(deck.Count>0){
                pendingCard=Pop(deck);Note(Stage?"获得一张私有符卡":"抽到"+pendingCard);
                if(S.Hand.Count==3){Phase="draw";return;}
                S.Hand.Add(pendingCard);pendingCard="";
            }else Note("牌库已空");
            End(now);
        }
        public int Score(int seat){
            int purchases=0,investment=0;
            for(int i=0;i<Board.Length;i++)if(Owners[i]==seat){purchases+=paid[i];investment+=Stage?upgradePaid[i]:Economy.UpgradeValue(upgradePaid[i]);}
            return Economy.Score(Seats[seat].Wallet,purchases,investment,Seats[seat].Fame);
        }
        public int Rank(int seat)=>Stage?StageRank(seat):Economy.Rank(Enumerable.Range(0,4).Select(i=>new ScoreEntry(i,Score(i),Seats[i].Fame,Seats[i].Cash))).Single(s=>s.Seat==seat).Rank;
        int Value(int i){
            if(Board[i].Kind=="property"){
                if(Owners[i]==ActiveSeat)return Levels[i]<3?25:0;
                if(Owners[i]>=0)return -Rent(i);
                return S.Wallet.CanSpend(Board[i].Price)?35+Board[i].BaseRent/3:0;
            }
            if(GrandTour && IncidentActive && incidentType!=0 && Board[i].Kind=="fame" && lastInvestigationRound[ActiveSeat]!=Round)return 125;
            if(GrandTour && IncidentActive && incidentType==2 && Board[i].Kind=="power" && S.Power<3)return 45;
            if(GrandTour && i==GrandTourBoard.Gateway && Round<RoundLimit-1)return 88;
            return Board[i].Kind=="fame"?65:Board[i].Kind=="draw"?35:Board[i].Kind=="event"?22:10;
        }
        bool IsTravelGate(int node) => node==GrandTourBoard.Gateway || ExpandedTour && node==GrandTourBoard.NetherGateway;
        IEnumerable<int> VisitSites(){
            var seen=new HashSet<int>();
            foreach(int start in new[]{Board[N].Shortcut,Board[N].Next}){
                int at=start;
                for(int d=1;d<=Remaining;d++,at=Board[at].Next)
                    if((IsTravelGate(at)||CommissionTitle(Board[at].Id).Length>0) && seen.Add(at))yield return at;
            }
        }
        public string AiChoice(){
            var options=Options;if(options.Count==0)return "";
            if(Stage){string choice=StageAi();if(choice.Length>0)return choice;}
            if(GrandTour && Phase=="gateway")return Round<RoundLimit-1?"enter":"pass";
            if(CanReturn && Phase=="roll" && (Round>=RoundLimit-1 || Turn-enteredOnTurn[ActiveSeat]>=16))return "return";
            if(ExpandedTour && Phase=="route"){
                var sites=VisitSites().ToList();
                int gate=sites.Find(i=>IsTravelGate(i));
                if(gate!=0 && Round<=RoundLimit-2 && !discoveredNodes.Contains(gate==GrandTourBoard.Gateway?72:84))return "visit:"+gate;
                if((Turn+Round)%3==0)foreach(int site in sites)
                    if(!discoveredNodes.Contains(site) && !IsTravelGate(site))return "visit:"+site;
                if(Enumerable.Range(0,Remaining).Any(d=>IsTravelGate(Forward(Board[N].Shortcut,d))) && Round<=RoundLimit-2)return "short";
            }
            if(Phase=="route")return Value(AfterRoute(true))-FirstFee(true)>Value(AfterRoute(false))-FirstFee(false)?"short":"main";
            if(Phase=="dice"){
                if(options.Any(o=>o.Id=="reroll")&&Value(Forward(N,RawDice))+12<Enumerable.Range(1,6).Average(d=>Value(Forward(N,d))))return "reroll";
                options=options.Where(o=>o.Id!="reroll").ToList();
                var best=options.OrderByDescending(o=>Value(Forward(N,RawDice+DiceBonus+(o.Id=="plus"?1:o.Id=="minus"?-1:0)))-(o.Id=="dice"?0:8)).First();
                return best.Id;
            }
            if(Phase=="roll"){
                var investment=options.FirstOrDefault(o=>o.Id.StartsWith("invest:",StringComparison.Ordinal));
                if(investment!=null){
                    int target=int.Parse(investment.Id.Substring(7));
                    int cost=InvestmentCost(target);
                    if(S.Cash-cost>=220&&Traffic(target)*(Levels[target]==1?20:10)>cost/4)return investment.Id;
                }
                var gap=options.Where(o=>o.Id.StartsWith("gap:",StringComparison.Ordinal)).OrderByDescending(o=>Value(Forward(N,int.Parse(o.Id.Substring(4))))).FirstOrDefault();
                if(gap!=null&&Value(Forward(N,int.Parse(gap.Id.Substring(4))))>=45)return gap.Id;
                if(Stage){
                    var grand=options.Where(o=>o.Id.StartsWith("spark:",StringComparison.Ordinal)).Select(o=>int.Parse(o.Id.Substring(6))).Where(i=>Levels[i]>1)
                        .OrderByDescending(i=>Score(Owners[i])).ThenByDescending(i=>Rent(i)).ToList();
                    return grand.Count>0?"spark:"+grand[0]:"roll";
                }
                for(int d=3;d<=8;d++){int at=Forward(N,d);if(Owners[at]>=0&&Owners[at]!=ActiveSeat&&options.Any(o=>o.Id=="spark:"+at))return "spark:"+at;}
                return options.Any(o=>o.Id=="wind")?"wind":"roll";
            }
            if(Phase=="buy"&&options.Any(o=>o.Id=="license"))return "license";
            return options[0].Id;
        }
    }
}

