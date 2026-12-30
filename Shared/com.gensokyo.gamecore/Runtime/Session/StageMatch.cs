// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Domain;

namespace GP.Session
{
    [Serializable] public sealed class StageBill
    {
        public int due,paid,after,shortfall;
        public int[] sales=Array.Empty<int>();
    }
    public sealed partial class QuickMatch
    {
        public const string StageRuleset="stage36-v2.8";
        public const string Demand="追讨符", Barrier="折半结界";
        public bool Stage { get; }
        // Stage economy: a small wage, rents that climb twice, help for whoever trails, and a purse that offsets turn order.
        public const int StageWage=60, StageRelief=60, StageSeatBonus=15, StageRiseRound=6, StagePeakRound=10, StageHeatReward=150;
        const int DemandCards=4, BarrierCards=4, SpareCards=3;
        public static int StageRentHalves(int round)=>round<StageRiseRound?2:round<StagePeakRound?3:5;
        public static string StageRentTrend(int round)=>round<StageRiseRound?"":round<StagePeakRound?"租金 ×1.5":"租金 ×2.5";
        int RentHalves=>Stage?StageRentHalves(Round):2;
        // Lv.1 landing rent before region and incident bonuses, also for land nobody owns yet.
        public int SiteRent(int node)=>Stage?Board[node].BaseRent*7*RentHalves/8:Board[node].BaseRent;
        bool Trailing(int seat)=>Enumerable.Range(0,4).Where(i=>!Eliminated(i)).All(i=>Score(i)>=Score(seat));
        // Nobody may dun the seat in last place while three or more remain; in a duel it would only kill the card.
        bool Dunnable(int seat)=>seat!=ActiveSeat&&!Eliminated(seat)&&(!Trailing(seat)||Enumerable.Range(0,4).Count(i=>!Eliminated(i))<3);
        public static int DemandDue(string action)=>action=="reimu"?0:action=="barrier"||action=="spirit"?30:60;
        public static int DefensePower(string action)=>action=="reimu"||action=="spirit"||action=="youmu"||action=="charm"?2:0;
        // Percent of the rent waived by a defence.
        public int RentCut(string action)=>action=="youmu"?Stage?60:40:action=="charm"?Stage?60:30:0;
        int StageIncome()=>StageWage+(Round>=StageRiseRound&&Trailing(ActiveSeat)?StageRelief:0);
        readonly int[] eliminatedOn={-1,-1,-1,-1}, commission=new int[4], acquired=new int[36];
        readonly bool[] defended=new bool[4], upgradedThisTurn=new bool[36];
        int purchaseOrder, responseSeat=-1, lastRound=12;
        long attackerDeadline, responseStarted;
        bool mistResolved;
        public int DecisionSeat=>Phase=="response"?responseSeat:ActiveSeat;
        public bool Eliminated(int seat)=>eliminatedOn[seat]>=0;
        public int EliminatedTurn(int seat)=>eliminatedOn[seat];
        public bool FinalRound=>Stage&&Round>=lastRound;
        public int Attacks { get; private set; }
        public int Defenses { get; private set; }
        public int Liquidations { get; private set; }
        public int Deliveries { get; private set; }
        public string CommissionStatus(int seat)=>new[]{"未登记","热源：去10取件","热源：送16旧都","花信：去13取件","花信：送20白玉楼","已完成","终局清除"}[commission[seat]];
        static string SeatName(int seat)=>(char)('A'+seat)+"席";
        void SetupStageDeck()
        {
            var prices=Board.Where(n=>n.Price>0).Select(n=>n.Price).OrderBy(x=>x).ToArray();
            int cash=((prices[(prices.Length-1)/2]+prices[prices.Length/2])/2*3)/10*10;
            deck.Clear(); discard.Clear();
            foreach(string card in Cards)deck.AddRange(Enumerable.Repeat(card,SpareCards));
            deck.AddRange(Enumerable.Repeat(Demand,DemandCards));deck.AddRange(Enumerable.Repeat(Barrier,BarrierCards));
            Shuffle(deck);
            for(int i=0;i<4;i++){Seats[i].Wallet=new Wallet(cash+StageSeatBonus*i,0);Seats[i].Hand.Clear();}
            for(int round=0;round<3;round++)for(int seat=0;seat<4;seat++)Seats[seat].Hand.Add(Pop(deck));
        }
        void StageBegin()
        {
            Array.Clear(defended,0,4);Array.Clear(upgradedThisTurn,0,36);
            if(Round%3==0&&S.Hand.Count<3){Restock();if(deck.Count>0)S.Hand.Add(Pop(deck));}
        }
        public void FinishAfterRound(){if(Stage&&!Finished){lastRound=Round;Revision++;Note("主持宣布：本轮结束后结算");}}
        void StageFinish()
        {
            Phase="result";Remaining=0;
            for(int i=0;i<4;i++)if(commission[i]>0&&commission[i]<5)commission[i]=6;
            Note(Enumerable.Range(0,4).Count(i=>!Eliminated(i))==1?"最后存活者获胜":"轮末资产结算 · 同分依次比较名望、现金，仍相同并列");
        }
        bool CheckLastStanding()
        {
            if(Enumerable.Range(0,4).Count(i=>!Eliminated(i))>1)return false;
            StageFinish();return true;
        }
        void StageEnd(long now)
        {
            if(Finished)return;
            if(!Eliminated(ActiveSeat))StageWaypoint(N);
            if(CheckLastStanding())return;
            int ended=Round;
            do {
                Turn++;
                if(Turn>=lastRound*4){StageFinish();return;}
            }while(Eliminated(ActiveSeat));
            Begin(now);
            if(Turn==4)Note("第二轮红雾 · 调查有效贡献另加1名望");
            if(Round>ended&&StageRentHalves(Round)!=StageRentHalves(ended))Note("第"+Round+"轮起"+StageRentTrend(Round)+(Round==StageRiseRound?"，末位每回合多领"+StageRelief+"币":""));
        }
        public StageBill PreviewStageBill(int debtor,int due)
        {
            int cash=Seats[debtor].Cash;var sales=new List<int>();
            foreach(int node in Enumerable.Range(0,Board.Length).Where(n=>Owners[n]==debtor).OrderBy(n=>acquired[n]).ThenBy(n=>Board[n].Id,StringComparer.Ordinal)){
                if(cash>=due)break;
                sales.Add(node);cash+=Board[node].Price/2;
            }
            return new StageBill{due=due,paid=Math.Min(due,cash),after=Math.Max(0,cash-due),shortfall=Math.Max(0,due-cash),sales=sales.ToArray()};
        }
        int StageTransfer(int debtor,int creditor,int due,string reason)
        {
            var payer=Seats[debtor];
            foreach(int node in PreviewStageBill(debtor,due).sales){
                int refund=Board[node].Price/2;
                payer.Wallet=payer.Wallet.Credit(refund);Owners[node]=-1;Levels[node]=paid[node]=upgradePaid[node]=acquired[node]=0;
                Liquidations++;Note(SeatName(debtor)+"变卖"+Board[node].Name+" +"+refund+"币，失去经营权");
            }
            int actual=Math.Min(due,payer.Cash);
            payer.Wallet=payer.Wallet.Spend(actual);Seats[creditor].Wallet=Seats[creditor].Wallet.Credit(actual);
            Note(SeatName(debtor)+"向"+SeatName(creditor)+"支付"+reason+" "+actual+"币");
            if(actual<due){
                eliminatedOn[debtor]=Turn;discard.AddRange(payer.Hand);payer.Hand.Clear();commission[debtor]=6;
                Note(SeatName(debtor)+"破产，缺口"+(due-actual)+"币注销");CheckLastStanding();
            }
            return actual;
        }
        void StageOptions(Action<string,string> add)
        {
            if(Round>=3&&commission[ActiveSeat]==0){add("job:1","登记热源快递 · 走主路经过10→16 +"+StageHeatReward+"币");add("job:3","登记白玉楼花信 · 经过13→20 +2名望");}
            if(activeUsed)return;
            for(int n=0;n<Board.Length;n++)if(Owners[n]==ActiveSeat&&Levels[n]<3&&!upgradedThisTurn[n]&&S.Cash>=InvestmentCost(n))
                add("invest:"+n,"扩建"+Board[n].Name+" · "+InvestmentCost(n)+"币，现金 "+S.Cash+"→"+(S.Cash-InvestmentCost(n))+"；租 "+Rent(n)+"→"+RentAtLevel(n,Levels[n]+1)+"，路费 "+PassFee(n)+"→"+FeeAtLevel(Levels[n]+1));
            if(S.Hand.Contains(Demand))for(int i=0;i<4;i++)if(Dunnable(i))
                add("demand:"+i,"追讨符 · 向"+SeatName(i)+"追讨60币（确认出牌）");
        }
        bool ExecuteStage(string id,long now)
        {
            if(id.StartsWith("job:",StringComparison.Ordinal)){
                commission[ActiveSeat]=int.Parse(id.Substring(4));StageWaypoint(N);Note("登记"+CommissionStatus(ActiveSeat));return true;
            }
            if(id.StartsWith("demand:",StringComparison.Ordinal)){
                responseSeat=int.Parse(id.Substring(7));UseCard(Demand,0);activeUsed=true;Attacks++;
                attackerDeadline=DeadlineMs;responseStarted=now;DeadlineMs=now+6000;Phase="response";
                Note(SeatName(ActiveSeat)+"向"+SeatName(responseSeat)+"追讨60币 · 等待应答");return true;
            }
            if(Phase!="response")return false;
            int due=DemandDue(id);var responder=Seats[responseSeat];
            if(id!="pay"){
                defended[responseSeat]=true;Defenses++;responder.Power-=DefensePower(id);
                if(id=="barrier"){responder.Hand.Remove(Barrier);discard.Add(Barrier);}
                if(id=="reimu")responder.ReadyRound=Round+2;
                Note(SeatName(responseSeat)+(id=="reimu"?"梦想封印 −2P · 免付追讨":(id=="barrier"?"折半结界":"灵力抵挡 −2P")+" · 应付60→30币"));
            }
            DeadlineMs=attackerDeadline+(now-responseStarted);Phase="roll";
            if(due>0)StageTransfer(responseSeat,ActiveSeat,due,"追讨款");
            responseSeat=-1;return true;
        }
        // What the next steps would do for an open delivery, following the main road after this fork.
        public string RouteErrand(bool shortcut)
        {
            if(!Stage||Phase!="route")return "";
            int state=commission[ActiveSeat];string goal=state==1?"10":state==2?"16":state==3?"13":state==4?"20":"";
            if(goal.Length==0)return "";
            for(int step=1,at=shortcut?Board[N].Shortcut:Board[N].Next;step<=Remaining;step++,at=Board[at].Next)
                if(Board[at].Id==goal)return state==1?"可取热源":state==3?"可取花信":state==2?"送达热源 +"+StageHeatReward+"币":"送达花信 +2名望";
            return "";
        }
        void StageWaypoint(int node)
        {
            string id=Board[node].Id;int state=commission[ActiveSeat];
            if((state==1&&id=="10")||(state==3&&id=="13")){
                commission[ActiveSeat]++;Note("已取件 · "+CommissionStatus(ActiveSeat));return;
            }
            if((state==2&&id=="16")||(state==4&&id=="20")){
                if(state==2)S.Wallet=S.Wallet.Credit(StageHeatReward);else S.Fame+=2;
                commission[ActiveSeat]=5;Deliveries++;Note(state==2?"热源交付 +"+StageHeatReward+"币":"花信交付 +2名望");
            }
        }
        int StageRank(int seat)
        {
            if(Eliminated(seat))return 1+Enumerable.Range(0,4).Count(i=>!Eliminated(i)||eliminatedOn[i]>eliminatedOn[seat]);
            return Economy.Rank(Enumerable.Range(0,4).Where(i=>!Eliminated(i)).Select(i=>new ScoreEntry(i,Score(i),Seats[i].Fame,Seats[i].Cash))).Single(x=>x.Seat==seat).Rank;
        }
        string StageAi()
        {
            if(Phase=="response"){
                var answer=Options.FirstOrDefault(o=>o.Id=="reimu")??Options.FirstOrDefault(o=>o.Id=="barrier")??Options.FirstOrDefault(o=>o.Id=="spirit"&&Seats[responseSeat].Power>=3);
                return answer?.Id??"pay";
            }
            if(Phase=="route"&&RouteErrand(false).Length>0&&RouteErrand(true).Length==0)return "main";
            if(Phase=="roll"){
                var job=Options.FirstOrDefault(o=>o.Id==((Turn/4+ActiveSeat)%2==0?"job:1":"job:3"));if(job!=null)return job.Id;
                var attack=Options.Where(o=>o.Id.StartsWith("demand:",StringComparison.Ordinal)).OrderByDescending(o=>Score(int.Parse(o.Id.Substring(7)))).FirstOrDefault();
                if(attack!=null)return attack.Id;
            }
            return "";
        }
    }
}
