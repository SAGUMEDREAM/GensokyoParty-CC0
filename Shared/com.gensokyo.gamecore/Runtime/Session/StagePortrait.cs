// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;

namespace GP.Session
{
    [Serializable] public sealed class StageRoll
    {
        public int sequence,turn,seat,raw,steps;
        public bool confirmed,automatic;
        public string requestId="",decisionId="";
    }
    [Serializable] public sealed class StageMotion
    {
        public int sequence,seat,from;
        public int[] path=Array.Empty<int>();
    }
    [Serializable] public sealed class StageBoardView
    {
        public int index,next,shortcut,price,owner,level,rent,fee;
        public float x,z;
        public string id="",name="",region="",kind="";
    }
    [Serializable] public sealed class StageScoreView {public int seat,score,cash,assets,fame;}
    [Serializable] public sealed class StageBillView {public string action="";public StageBill quote=new StageBill();}
    [Serializable] public sealed class StageDecisionQuote
    {
        public string action="",kind="",place="";
        public int node,before,power,baseRent,rent,nextRent,fee,nextFee,level,nextLevel;
        public string errand="";
        public StageBill bill=new StageBill();
    }
    public sealed partial class QuickMatch
    {
        public StageDecisionQuote[] StageDecisionQuotes(int seat)
        {
            if(!Stage||seat<0||seat!=DecisionSeat||Finished||!new[]{"buy","upgrade","route","response","rent"}.Contains(Phase))return Array.Empty<StageDecisionQuote>();
            return Options.Select(o=>{
                int node=Phase=="route"?AfterRoute(o.Id=="short"):Seats[seat].Node,cost=0,power=0;
                if(Phase=="buy"&&o.Id!="pass"){cost=PurchaseCost(node,o.Id=="license");power=o.Id=="license"?1:0;}
                else if(Phase=="upgrade"&&o.Id=="upgrade")cost=InvestmentCost(node);
                else if(Phase=="route")cost=FirstFee(o.Id=="short");
                else if(Phase=="response"){cost=DemandDue(o.Id);power=DefensePower(o.Id);}
                else if(Phase=="rent"){cost=Rent(node)-Rent(node)*RentCut(o.Id)/100;power=DefensePower(o.Id);}
                int level=Levels[node],next=Phase=="buy"&&o.Id!="pass"?1:Phase=="upgrade"&&o.Id=="upgrade"?level+1:level;
                return new StageDecisionQuote{action=o.Id,kind=Phase,place=Board[node].Name,node=node,before=Seats[seat].Cash,power=power,
                    level=level,nextLevel=next,baseRent=SiteRent(node),rent=Rent(node),nextRent=Phase=="upgrade"?RentAtLevel(node,next):Rent(node),
                    fee=PassFee(node),nextFee=next>0?FeeAtLevel(next):0,errand=Phase=="route"?RouteErrand(o.Id=="short"):"",bill=PreviewStageBill(seat,cost)};
            }).ToArray();
        }
    }
    [Serializable] public sealed class StagePortraitSnapshot
    {
        public StageView state=new StageView();
        public bool accepted,retry,mist;
        public string error="",kind="Unity舞台主机",scenario="normal";
        public string protocol=StageWebContract.Protocol,resources=StageWebContract.Resources;
        public string streamId="";
        public long now,deadline;
        public int turn,raw,steps,remaining,diceBonus,contributions,skillReadyRound;
        public StageBoardView[] board=Array.Empty<StageBoardView>();
        public StageScoreView[] scores=Array.Empty<StageScoreView>();
        public StageBillView[] bills=Array.Empty<StageBillView>();
        public StageDecisionQuote[] decisions=Array.Empty<StageDecisionQuote>();
        public StageRoll[] rolls=Array.Empty<StageRoll>();
        public StageMotion motion=null!;
        public StagePresentationEvent[] events=Array.Empty<StagePresentationEvent>();
        public bool[] shortcuts=Array.Empty<bool>();
    }
    // Presentation history only. The match remains the sole source of dice, paths and money.
    public sealed class StagePortraitFeed
    {
        readonly List<StageRoll> rolls=new List<StageRoll>();
        readonly List<StagePresentationEvent> events=new List<StagePresentationEvent>();
        readonly string streamId=Guid.NewGuid().ToString("N");
        int eventSequence;
        StageMotion motion=null!;
        int sequence;
        public void Record(QuickMatch game,string action,int turn,int seat,int from,string requestId="",string decisionId="",int[] beforeCash=null!,int decisionSeat=-1,string beforePhase="")
        {
            bool rolled=action=="roll"||action=="timeout-roll";
            if(rolled)rolls.Add(new StageRoll{sequence=rolls.Count+1,turn=turn,seat=seat,raw=game.RawDice,steps=game.Steps,confirmed=game.Phase!="dice",automatic=action=="timeout-roll",requestId=requestId,decisionId=decisionId});
            var roll=rolls.LastOrDefault(r=>r.turn==turn);
            if(roll!=null&&action=="reroll")roll.raw=game.RawDice;
            if(roll!=null&&(action=="dice"||action=="reroll"||action=="plus"||action=="minus"||action=="timeout")){roll.steps=game.Steps;roll.confirmed=true;}
            if(game.Path.Count>0)motion=new StageMotion{sequence=++sequence,seat=seat,from=from,path=game.Path.ToArray()};
            events.Add(new StagePresentationEvent{sequence=++eventSequence,turn=turn,seat=seat,decisionSeat=decisionSeat<0?seat:decisionSeat,from=from,
                action=action,phase=game.Phase,beforePhase=beforePhase,message=game.Message,raw=game.RawDice,steps=game.Steps,path=game.Path.ToArray(),beforeCash=beforeCash==null?Array.Empty<int>():(int[])beforeCash.Clone(),
                nodes=game.Seats.Select(s=>s.Node).ToArray(),cash=game.Seats.Select(s=>s.Cash).ToArray()});
            if(events.Count>128)events.RemoveAt(0);
        }
        public StagePortraitSnapshot Snapshot(StageView state,QuickMatch game,long now)
        {
            var view=new StagePortraitSnapshot{state=state,accepted=state.accepted,retry=state.retry,error=state.error,now=now,streamId=streamId};
            if(game==null||!state.ok)return view;
            view.scenario=game.Rehearsal?"rehearsal":"normal";view.turn=game.Turn;view.raw=game.RawDice;view.steps=game.Steps;view.remaining=game.Remaining;
            view.diceBonus=game.DiceBonus;
            view.shortcuts=(bool[])game.ShortcutOpen.Clone();
            view.deadline=game.DeadlineMs-(game.Phase=="response"?0:2000);view.mist=game.Mist;view.contributions=game.MistContributions;
            view.skillReadyRound=state.seat<0?0:game.Seats[state.seat].ReadyRound;
            if(state.actions.Length>0)view.decisions=game.StageDecisionQuotes(state.seat);
            view.board=game.Board.Select((n,i)=>new StageBoardView{index=i,id=n.Id,name=n.Name,region=n.Region,kind=n.Kind,x=n.X,z=n.Z,next=n.Next,shortcut=n.Shortcut,price=n.Price,owner=game.Owners[i],level=game.Levels[i],rent=game.Rent(i),fee=game.PassFee(i)}).ToArray();
            view.scores=Enumerable.Range(0,4).Select(i=>new StageScoreView{seat=i,score=game.Score(i),cash=game.Seats[i].Cash,assets=game.Score(i)-game.Seats[i].Cash-game.Seats[i].Fame*50,fame=game.Seats[i].Fame*50}).ToArray();
            if(state.seat>=0&&state.seat==game.DecisionSeat&&(game.Phase=="response"||game.Phase=="rent"))
                view.bills=game.Options.Select(o=>new StageBillView{action=o.Id,quote=game.PreviewStageBill(state.seat,game.Phase=="response"?QuickMatch.DemandDue(o.Id):game.Rent(game.Seats[state.seat].Node)-game.Rent(game.Seats[state.seat].Node)*game.RentCut(o.Id)/100)}).ToArray();
            view.rolls=rolls.ToArray();view.motion=motion;view.events=events.ToArray();
            return view;
        }
    }
}
