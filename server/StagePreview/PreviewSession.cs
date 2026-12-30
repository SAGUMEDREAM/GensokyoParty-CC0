// SPDX-License-Identifier: CC0-1.0
using System.Diagnostics;
using System.Security.Cryptography;
using GP.Session;

public sealed class PreviewRoll
{
    public int sequence,turn,seat,raw,steps;
    public bool confirmed,automatic;
    public string requestId="",decisionId="";
}
public sealed class PreviewMotion
{
    public int sequence,seat,from;
    public int[] path=Array.Empty<int>();
}
// Local preview transport. All money, cards, dice, deadlines and winners remain in QuickMatch.
public sealed class PreviewSession
{
    readonly object gate=new();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly StageRoom room=new();
    readonly string[] tokens=new string[4];
    readonly List<PreviewRoll> rolls=new();
    readonly List<object> journal=new();
    readonly bool bots;
    readonly int ownSeat,seed;
    readonly string scenario;
    long busyUntil,nextBot;
    int motionSequence,inputSequence;
    PreviewMotion? motion;
    public string OwnToken=>tokens[ownSeat];
    public PreviewSession(PreviewStart start)
    {
        ownSeat=start.seat;bots=start.bots;scenario=start.scenario;
        seed=start.seed??RandomNumberGenerator.GetInt32(int.MaxValue);
        for(int i=0;i<4;i++)tokens[i]=room.Claim(room.Code(i),0).token;
        if(scenario=="normal")room.Start(seed,0);else room.Attach(QuickMatch.CreateStageRehearsal(scenario,0));
        nextBot=1800;
    }
    void Present(string action,string requestId,string decision,int turn,int seat,int from,long now)
    {
        var g=room.Match;
        if(action=="roll"||action=="timeout-roll")rolls.Add(new PreviewRoll{
            sequence=rolls.Count+1,turn=turn,seat=seat,raw=g.RawDice,steps=g.Steps,
            confirmed=g.Phase!="dice",automatic=action=="timeout-roll",requestId=requestId,decisionId=decision
        });
        var roll=rolls.LastOrDefault(r=>r.turn==turn);
        if(roll!=null&&new[]{"dice","plus","minus","timeout"}.Contains(action)){roll.steps=g.Steps;roll.confirmed=true;}
        if(g.Path.Count>0)motion=new PreviewMotion{sequence=++motionSequence,seat=seat,from=from,path=g.Path.ToArray()};
        long duration=(action=="roll"||action=="timeout-roll"?1000:0)+g.Path.Count*150;
        busyUntil=now+duration;nextBot=Math.Max(busyUntil+700,now+1400);
        journal.Add(new {index=++inputSequence,action,requestId,decisionId=decision,turn,seat,at=now,phase=g.Phase,raw=g.RawDice,steps=g.Steps,path=g.Path.ToArray(),message=g.Message});
    }
    public object Action(StageCommand command)
    {
        lock(gate){
            long now=clock.ElapsedMilliseconds;var g=room.Match;
            int turn=g.Turn,seat=g.ActiveSeat,from=g.Seats[seat].Node;
            var ack=room.Action(command,now,id=>g.Act(id,now),now<busyUntil);
            if(ack.accepted&&!ack.retry)Present(command.action,command.requestId,command.decisionId,turn,seat,from,now);
            return SnapshotLocked(command.token,false,ack);
        }
    }
    public void Tick()
    {
        lock(gate){
            long now=clock.ElapsedMilliseconds;var g=room.Match;
            if(g.Finished)return;
            int turn=g.Turn,seat=g.ActiveSeat,from=g.Seats[seat].Node;long revision=g.Revision;
            string decision=room.DecisionId,phase=g.Phase;
            g.Timeout(now);
            if(g.Revision!=revision){room.Changed();Present(phase=="roll"?"timeout-roll":"timeout","timeout:"+decision,decision,turn,seat,from,now);return;}
            if(!bots||g.DecisionSeat==ownSeat||now<nextBot||now<busyUntil)return;
            string choice=scenario=="economy"&&g.ActiveSeat==1&&g.Options.Any(o=>o.Id=="demand:0")?"demand:0":g.AiChoice();
            var command=new StageCommand{token=tokens[g.DecisionSeat],version=room.Version,decisionId=decision,requestId="bot:"+inputSequence,action=choice};
            var ack=room.Action(command,now,id=>g.Act(id,now),false);
            if(ack.accepted)Present(command.action,command.requestId,decision,turn,seat,from,now);
        }
    }
    public object Snapshot(string token,bool isPublic=false){lock(gate)return SnapshotLocked(token,isPublic,null);}
    object SnapshotLocked(string token,bool isPublic,StageView? ack)
    {
        long now=clock.ElapsedMilliseconds;var g=room.Match;
        // The public endpoint never contains hands, card choices, draft targets or credentials.
        var state=room.View(isPublic?tokens[0]:token,now,now<busyUntil);
        if(isPublic){state.seat=-1;state.hand=Array.Empty<string>();state.cardHelp=Array.Empty<string>();state.actions=Array.Empty<StageAction>();}
        if(!state.ok)return new{state};
        return new{
            state,accepted=ack?.accepted??false,retry=ack?.retry??false,error=ack?.error??"",
            kind="本地预览主机 · 共用C#规则 · 非Unity/WebGL联机",scenario,now,
            turn=g.Turn,raw=g.RawDice,steps=g.Steps,remaining=g.Remaining,diceBonus=g.DiceBonus,
            deadline=g.DeadlineMs-(g.Phase=="response"?0:2000),busyUntil,
            mist=g.Mist,contributions=g.MistContributions,
            skillReadyRound=isPublic?0:g.Seats[state.seat].ReadyRound,
            decisions=isPublic||state.actions.Length==0?Array.Empty<StageDecisionQuote>():g.StageDecisionQuotes(state.seat),
            bills=isPublic||state.seat!=g.DecisionSeat?null:g.Options.Where(o=>g.Phase=="response"||g.Phase=="rent").Select(o=>new{
                action=o.Id,quote=g.PreviewStageBill(state.seat,g.Phase=="response"?(o.Id=="barrier"?30:60):g.Rent(g.Seats[state.seat].Node)-g.Rent(g.Seats[state.seat].Node)*(o.Id=="youmu"?40:o.Id=="charm"?30:0)/100)
            }).ToArray(),
            board=g.Board.Select((n,i)=>new{index=i,id=n.Id,name=n.Name,region=n.Region,kind=n.Kind,x=n.X,z=n.Z,next=n.Next,shortcut=n.Shortcut,
                price=n.Price,owner=g.Owners[i],level=g.Levels[i],rent=g.Rent(i),fee=g.PassFee(i)}).ToArray(),
            rolls=rolls.ToArray(),motion,journal=journal.ToArray(),
            statistics=new{purchases=g.Purchases,upgrades=g.Upgrades,liquidations=g.Liquidations,attacks=g.Attacks,defenses=g.Defenses},
            scores=Enumerable.Range(0,4).Select(i=>new{seat=i,score=g.Score(i),cash=g.Seats[i].Cash,assets=g.Score(i)-g.Seats[i].Cash-g.Seats[i].Fame*50,fame=g.Seats[i].Fame*50}).ToArray()
        };
    }
}
