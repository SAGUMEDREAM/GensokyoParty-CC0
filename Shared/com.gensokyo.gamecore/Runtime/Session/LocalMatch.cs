// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Contracts;
using GP.Domain;

namespace GP.Session
{
    public enum MatchPhase { Roll, Route, Purchase, Upgrade, Result, RentDefense }
    public enum MatchAction { Roll, Route, Purchase, Upgrade, Pass, UseSkill }
    public enum MatchEventKind { Rolled, Moved, Landed, Purchased, Upgraded, RentPaid, PowerGained, FameGained, TurnStarted, Finished, SkillUsed }
    public sealed class MatchEvent
    {
        internal MatchEvent(MatchEventKind kind,int seat,string node="",int amount=0,int other=-1,string edge="")
        {Kind=kind;Seat=seat;Node=node;Amount=amount;OtherSeat=other;EdgeId=edge;}
        public MatchEventKind Kind {get;}
        public int Seat {get;}
        public string Node {get;}
        public int Amount {get;}
        public int OtherSeat {get;}
        public string EdgeId {get;}
    }
    public sealed class MatchReply
    {
        internal MatchReply(bool accepted,string reason,IEnumerable<MatchEvent>? events=null)
        {Accepted=accepted;Reason=reason;Events=Array.AsReadOnly((events??Array.Empty<MatchEvent>()).ToArray());}
        public bool Accepted {get;}
        public string Reason {get;}
        public IReadOnlyList<MatchEvent> Events {get;}
    }
    public sealed class MatchChoice
    {
        public MatchChoice(MatchAction action,string? edgeId=null){Action=action;EdgeId=edgeId;}
        public MatchAction Action {get;}
        public string? EdgeId {get;}
    }
    public sealed class MatchInput
    {
        internal MatchInput(int seat,long revision,MatchAction action,string? edge,long time,bool timeout)
        {Seat=seat;Revision=revision;Action=action;EdgeId=edge;NowMs=time;Timeout=timeout;}
        public int Seat {get;}
        public long Revision {get;}
        public MatchAction Action {get;}
        public string? EdgeId {get;}
        public long NowMs {get;}
        public bool Timeout {get;}
    }
    public sealed class LocalSeat
    {
        internal LocalSeat(string id,Wallet wallet,int power,int fame,string node,string character,int cooldown){Id=id;Wallet=wallet;Power=power;Fame=fame;Node=node;CharacterId=character;SkillCooldownTurns=cooldown;}
        public string Id {get;}
        public Wallet Wallet {get;}
        public int Power {get;}
        public int Fame {get;}
        public string Node {get;}
        public string CharacterId {get;}
        public int SkillCooldownTurns {get;}
    }
    public sealed class LocalProperty
    {
        internal LocalProperty(PropertyDefinition definition,int owner=-1,int level=0,int paid=0,int upgrades=0)
        {Definition=definition;OwnerSeat=owner;Level=level;PurchasePaid=paid;UpgradePaid=upgrades;}
        public PropertyDefinition Definition {get;}
        public int OwnerSeat {get;}
        public int Level {get;}
        public int PurchasePaid {get;}
        public int UpgradePaid {get;}
    }

    /// <summary>Offline four-seat, five-round authority; movement delegates to the existing LocalSession.
    /// Explicit seed/time and replayable accepted inputs. It contains no clock, graphics or I/O.</summary>
    public sealed class LocalMatch
    {
        public const string ContentVersion="v06-local01";
        public const int RoundLimit=5;
        private readonly LocalSession movement;
        private readonly string[] ids;
        private static readonly string[] characterIds={"reimu","marisa","sakuya","cirno","sanae","youmu","nitori","yukari"};
        private readonly string[] characters=new string[4];
        private readonly int[] personalTurns=new int[4],skillReadyTurn=new int[4];
        private readonly Wallet[] wallets=new Wallet[4];
        private readonly int[] powers={2,2,2,2};
        private readonly int[] fame=new int[4];
        private readonly Dictionary<string,LocalProperty> properties;
        private readonly List<MatchInput> inputs=new List<MatchInput>();
        private readonly BoardGraph board;
        private long lastNow;
        private int pendingRent;
        public LocalMatch(BoardGraph graph,IEnumerable<PropertyDefinition> definitions,byte[] seed,long nowMs,string humanCharacter="reimu")
        {
            if(nowMs<0||nowMs>long.MaxValue-LocalSession.TurnBudgetMs)throw new ArgumentOutOfRangeException(nameof(nowMs));
            int selected=Array.IndexOf(characterIds,humanCharacter);
            if(selected<0)throw new ArgumentException("Unknown human character.",nameof(humanCharacter));
            board=graph??throw new ArgumentNullException(nameof(graph));
            if(!graph.NodeIds.SequenceEqual(Enumerable.Range(0,24).Select(i=>i.ToString("00")))||graph.Edges.Count(e=>e.Kind==EdgeKind.Shortcut)!=3)
                throw new ArgumentException("The local slice requires the pinned 24-node/3-shortcut board.");
            properties=definitions.ToDictionary(d=>d.Node,d=>new LocalProperty(d),StringComparer.Ordinal);
            if(properties.Count!=16||properties.Keys.Any(n=>!graph.NodeIds.Contains(n))||properties.Values.GroupBy(p=>p.Definition.Region).Count()!=8||properties.Values.GroupBy(p=>p.Definition.Region).Any(g=>g.Count()!=2))
                throw new ArgumentException("Expected sixteen properties in eight pairs.");
            ids=new[]{"human","ai-1","ai-2","ai-3"};
            var random=new DeterministicRandom(seed);
            for(int i=3;i>0;i--){var draw=random.DrawBounded(i+1);random=draw.Next;int j=(int)draw.Value;string temp=ids[i];ids[i]=ids[j];ids[j]=temp;}
            // Seating and movement have separate deterministic streams, no client-supplied dice.
            byte[] movementSeed=(byte[])seed.Clone();movementSeed[0]^=0xA7;
            movement=new LocalSession(graph,"local-play",ContentVersion,ids,Enumerable.Repeat("00",4),true,movementSeed,nowMs);
            for(int i=0;i<4;i++){
                wallets[i]=new Wallet(1000,0);
                int offset=ids[i]=="human"?0:int.Parse(ids[i].Substring(3),System.Globalization.CultureInfo.InvariantCulture);
                characters[i]=characterIds[(selected+offset)%characterIds.Length];
            }
            HumanSeat=Array.IndexOf(ids,"human");lastNow=nowMs;
            BeginTurn(nowMs,new List<MatchEvent>());
        }
        public long Revision {get;private set;}
        public int ActiveSeat {get;private set;}
        public int HumanSeat {get;}
        public int CompletedTurns {get;private set;}
        public int Round=>Math.Min(RoundLimit,CompletedTurns/4+1);
        public MatchPhase Phase {get;private set;}
        public long DeadlineMs {get;private set;}
        public int LastDice {get;private set;}
        public IReadOnlyList<MatchInput> Inputs=>inputs.AsReadOnly();
        public IReadOnlyList<LocalProperty> Properties=>Array.AsReadOnly(properties.Values.OrderBy(p=>p.Definition.Node,StringComparer.Ordinal).ToArray());
        public IReadOnlyList<LocalSeat> Seats
        {
            get
            {
                var view=movement.GetView(null,lastNow).Public;
                return Array.AsReadOnly(ids.Select((id,i)=>new LocalSeat(id,wallets[i],powers[i],fame[i],view.Seats.Single(p=>p.SeatId==id).NodeId,characters[i],Math.Max(0,skillReadyTurn[i]-personalTurns[i]))).ToArray());
            }
        }
        public IReadOnlyList<string> Routes=>Phase==MatchPhase.Route
            ?(IReadOnlyList<string>)Array.AsReadOnly(movement.GetView(ids[ActiveSeat],lastNow).Own!.LegalActions.Where(a=>a.Type==ActionType.ChooseEdge).Select(a=>a.EdgeId!).ToArray())
            :Array.Empty<string>();
        public LocalProperty? LandingProperty=>properties.TryGetValue(Seats[ActiveSeat].Node,out LocalProperty p)?p:null;
        public int OfferPrice=>Phase==MatchPhase.Purchase?LandingProperty!.Definition.Price:Phase==MatchPhase.Upgrade?Economy.UpgradePrice(LandingProperty!.Definition.Price,LandingProperty.Level):0;
        public bool CanTrade=>(Phase==MatchPhase.Purchase||Phase==MatchPhase.Upgrade)&&wallets[ActiveSeat].CanSpend(OfferPrice);
        public int PendingRent=>Phase==MatchPhase.RentDefense?pendingRent:0;
        public int DefendedRent=>PendingRent-PendingRent*40/100;
        public bool CanUseSkill=>Phase==MatchPhase.RentDefense&&ReadyToDefend&&pendingRent>0;
        private bool ReadyToDefend=>characters[ActiveSeat]=="youmu"&&powers[ActiveSeat]>=2&&personalTurns[ActiveSeat]>=skillReadyTurn[ActiveSeat];

        public MatchReply Act(int seat,long revision,MatchAction action,string? edge,long nowMs)
        {
            if(Phase==MatchPhase.Result)return Reject("finished");
            if(revision!=Revision)return Reject("stale revision");
            if(seat!=ActiveSeat)return Reject("wrong seat");
            if(!ValidTime(nowMs))return Reject("invalid time");
            if(nowMs>=DeadlineMs-LocalSession.SettlementMs)return Reject("manual window closed");
            bool legal=(Phase==MatchPhase.Roll&&action==MatchAction.Roll&&edge==null)||
                (Phase==MatchPhase.Route&&action==MatchAction.Route&&edge!=null&&Routes.Contains(edge))||
                (Phase==MatchPhase.RentDefense&&edge==null&&(action==MatchAction.Pass||(action==MatchAction.UseSkill&&CanUseSkill)))||
                (edge==null&&(Phase==MatchPhase.Purchase||Phase==MatchPhase.Upgrade)&&
                 (action==MatchAction.Pass||(CanTrade&&action==(Phase==MatchPhase.Purchase?MatchAction.Purchase:MatchAction.Upgrade))));
            if(!legal)return Reject("illegal action");
            var events=new List<MatchEvent>();
            if(action==MatchAction.Roll||action==MatchAction.Route)
            {
                var reply=Move(action,edge,nowMs,false,events);
                if(!reply)return Reject("movement rejected");
            }
            else if(Phase==MatchPhase.RentDefense)SettlePendingRent(action==MatchAction.UseSkill,nowMs,events);
            else
            {
                if(action!=MatchAction.Pass)
                {
                    LocalProperty p=LandingProperty!;int cost=OfferPrice;
                    wallets[seat]=wallets[seat].Spend(cost);
                    properties[p.Definition.Node]=action==MatchAction.Purchase
                        ?new LocalProperty(p.Definition,seat,1,cost)
                        :new LocalProperty(p.Definition,seat,p.Level+1,p.PurchasePaid,checked(p.UpgradePaid+cost));
                    events.Add(new MatchEvent(action==MatchAction.Purchase?MatchEventKind.Purchased:MatchEventKind.Upgraded,seat,p.Definition.Node,cost));
                }
                EndTurn(nowMs,events);
            }
            inputs.Add(new MatchInput(seat,Revision,action,edge,nowMs,false));Revision++;lastNow=nowMs;
            return new MatchReply(true,"accepted",events);
        }
        public MatchReply Tick(long nowMs)
        {
            if(Phase==MatchPhase.Result||!ValidTime(nowMs)||nowMs<DeadlineMs-LocalSession.SettlementMs)return Reject("timeout not due");
            int seat=ActiveSeat;var events=new List<MatchEvent>();
            if(Phase==MatchPhase.Roll||Phase==MatchPhase.Route)
            {
                if(!Move(MatchAction.Roll,null,nowMs,true,events))return Reject("movement timeout rejected");
                if(Phase==MatchPhase.Purchase||Phase==MatchPhase.Upgrade)EndTurn(nowMs,events);
            }
            else if(Phase==MatchPhase.RentDefense)SettlePendingRent(false,nowMs,events);
            else EndTurn(nowMs,events);
            inputs.Add(new MatchInput(seat,Revision,MatchAction.Pass,null,nowMs,true));Revision++;lastNow=nowMs;
            return new MatchReply(true,"timeout",events);
        }
        private bool Move(MatchAction action,string? edge,long now,bool timeout,List<MatchEvent> events)
        {
            var view=movement.GetView(ids[ActiveSeat],now).Public;
            Reply reply=timeout?movement.Timeout(view.TurnId,view.Revision,now):movement.Submit(ids[ActiveSeat],new ActionEnvelope(1,"m"+Revision,view.TurnId,view.Revision,action==MatchAction.Roll?ActionType.Roll:ActionType.ChooseEdge,edge),now);
            if(!reply.Accepted)return false;
            bool landed=false;
            foreach(var e in reply.Events)
            {
                if(e.Kind==EventKind.Rolled){LastDice=e.Dice;events.Add(new MatchEvent(MatchEventKind.Rolled,ActiveSeat,e.NodeId,LastDice));}
                else if(e.Kind==EventKind.Moved)events.Add(new MatchEvent(MatchEventKind.Moved,ActiveSeat,e.NodeId,edge:e.EdgeId??""));
                else if(e.Kind==EventKind.Landed){landed=true;events.Add(new MatchEvent(MatchEventKind.Landed,ActiveSeat,e.NodeId));}
            }
            lastNow=now;
            if(!landed){Phase=MatchPhase.Route;return true;}
            string node=Seats[ActiveSeat].Node;
            if(properties.TryGetValue(node,out LocalProperty p))
            {
                if(p.OwnerSeat<0){Phase=MatchPhase.Purchase;return true;}
                if(p.OwnerSeat==ActiveSeat&&p.Level<3){Phase=MatchPhase.Upgrade;return true;}
                if(p.OwnerSeat!=ActiveSeat)
                {
                    int rent=RentAt(p);
                    if(!timeout&&rent>0&&ReadyToDefend){pendingRent=rent;Phase=MatchPhase.RentDefense;return true;}
                    PayRent(p,rent,events);
                }
            }
            else if(node=="00"||node=="06")
            {
                int amount=Math.Min(5-powers[ActiveSeat],node=="06"?2:1);powers[ActiveSeat]+=amount;
                events.Add(new MatchEvent(MatchEventKind.PowerGained,ActiveSeat,node,amount));
            }
            else if(node=="18"){fame[ActiveSeat]++;events.Add(new MatchEvent(MatchEventKind.FameGained,ActiveSeat,node,1));}
            EndTurn(now,events);return true;
        }
        private void PayRent(LocalProperty property,int rent,List<MatchEvent> events)
        {
            wallets[ActiveSeat]=wallets[ActiveSeat].PayRent(rent);
            wallets[property.OwnerSeat]=wallets[property.OwnerSeat].Credit(rent);
            events.Add(new MatchEvent(MatchEventKind.RentPaid,ActiveSeat,property.Definition.Node,rent,property.OwnerSeat));
        }
        private void SettlePendingRent(bool defend,long now,List<MatchEvent> events)
        {
            LocalProperty property=LandingProperty!;int rent=pendingRent;
            if(defend){
                rent=DefendedRent;powers[ActiveSeat]-=2;skillReadyTurn[ActiveSeat]=personalTurns[ActiveSeat]+2;
                events.Add(new MatchEvent(MatchEventKind.SkillUsed,ActiveSeat,property.Definition.Node,pendingRent-rent,property.OwnerSeat));
            }
            PayRent(property,rent,events);pendingRent=0;EndTurn(now,events);
        }
        private void EndTurn(long now,List<MatchEvent> events)
        {
            CompletedTurns++;
            if(CompletedTurns==4*RoundLimit){Phase=MatchPhase.Result;events.Add(new MatchEvent(MatchEventKind.Finished,ActiveSeat));return;}
            movement.ResumeTurnAfterSettlement(now);
            ActiveSeat=Array.IndexOf(ids,movement.GetView(null,now).Public.ActiveSeatId);
            BeginTurn(now,events);
        }
        private void BeginTurn(long now,List<MatchEvent> events)
        {
            Phase=MatchPhase.Roll;DeadlineMs=now+LocalSession.TurnBudgetMs;
            personalTurns[ActiveSeat]++;
            wallets[ActiveSeat]=wallets[ActiveSeat].Credit(100);powers[ActiveSeat]=Math.Min(5,powers[ActiveSeat]+1);
            events.Add(new MatchEvent(MatchEventKind.TurnStarted,ActiveSeat,amount:100));
        }
        public int RentAt(LocalProperty property)=>property.OwnerSeat<0?0:Economy.Rent(property.Definition.Rent,property.Level,properties.Values.Where(p=>p.Definition.Region==property.Definition.Region).All(p=>p.OwnerSeat==property.OwnerSeat));
        public MatchChoice ChooseAiAction()
        {
            switch(Phase)
            {
                case MatchPhase.Roll:return new MatchChoice(MatchAction.Roll);
                case MatchPhase.Route:
                    string edge=Routes.OrderByDescending(id=>RouteValue(PredictLanding(id))).ThenBy(id=>id,StringComparer.Ordinal).First();
                    return new MatchChoice(MatchAction.Route,edge);
                case MatchPhase.Purchase:return new MatchChoice(CanTrade&&wallets[ActiveSeat].Cash-OfferPrice>=150?MatchAction.Purchase:MatchAction.Pass);
                case MatchPhase.Upgrade:return new MatchChoice(CanTrade&&wallets[ActiveSeat].Cash-OfferPrice>=180?MatchAction.Upgrade:MatchAction.Pass);
                case MatchPhase.RentDefense:return new MatchChoice(CanUseSkill?MatchAction.UseSkill:MatchAction.Pass);
                default:throw new InvalidOperationException("Match has finished.");
            }
        }
        private string PredictLanding(string edgeId)
        {
            var view=movement.GetView(ids[ActiveSeat],lastNow).Public;
            string node=Seats[ActiveSeat].Node;int remaining=view.RemainingSteps;
            while(remaining>0)
            {
                BoardEdge edge=board.Edges.Single(e=>e.Id==edgeId);
                StepResult step=board.Step(node,remaining,edge.Id,true);
                node=step.NodeId!;remaining=step.RemainingSteps;
                if(remaining>0)edgeId=board.Edges.Single(e=>e.FromNodeId==node&&e.Kind==EdgeKind.Main).Id;
            }
            return node;
        }
        private int RouteValue(string node)=>!properties.TryGetValue(node,out LocalProperty p)?0:p.OwnerSeat<0?50:p.OwnerSeat==ActiveSeat?(p.Level<3?80:15):-RentAt(p);
        public int PurchaseValue(int seat)=>properties.Values.Where(p=>p.OwnerSeat==seat).Sum(p=>p.PurchasePaid);
        public int UpgradeValue(int seat)=>properties.Values.Where(p=>p.OwnerSeat==seat).Sum(p=>Economy.UpgradeValue(p.UpgradePaid));
        public IReadOnlyList<ScoreEntry> Rankings()=>Economy.Rank(Enumerable.Range(0,4).Select(i=>new ScoreEntry(i,Economy.Score(wallets[i],PurchaseValue(i),UpgradeValue(i),fame[i]),fame[i],wallets[i].Cash)));
        public string StateKey()=>string.Join("|",Revision,CompletedTurns,ActiveSeat,Phase,DeadlineMs,LastDice,
            string.Join(";",Seats.Select((s,i)=>$"{s.Id},{s.Node},{s.Wallet.Cash},{s.Wallet.Debt},{s.Power},{s.Fame},{s.CharacterId},{personalTurns[i]},{skillReadyTurn[i]}")),
            string.Join(";",Properties.Select(p=>$"{p.Definition.Node},{p.OwnerSeat},{p.Level},{p.PurchasePaid},{p.UpgradePaid}")),pendingRent);
        private bool ValidTime(long now)=>now>=lastNow&&now<=long.MaxValue-LocalSession.TurnBudgetMs;
        private static MatchReply Reject(string reason)=>new MatchReply(false,reason);
    }
}
