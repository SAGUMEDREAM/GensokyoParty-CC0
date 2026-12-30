using System;
using System.Linq;
using GP.Session;

static class StageWebChecks
{
    public static void Run()
    {
        void Check(bool ok,string name){if(!ok)throw new Exception("Web: "+name);}
        var room=new StageRoom();var feed=new StagePortraitFeed();
        var a=room.Claim(room.Code(0),0);var b=room.Claim(room.Code(1),0);room.Start(62,0);
        var initial=feed.Snapshot(room.View(a.token,1),room.Match,1);
        var timeline=new StageWebTimeline();
        Check(timeline.Apply(initial).reset,"first snapshot restores without replay");
        var g=room.Match;var cmd=new StageCommand{token=a.token,requestId="web-roll",version=initial.state.version,
            decisionId=initial.state.decisionId,sessionId=initial.state.sessionId,protocol=StageWebContract.Protocol,
            resources=StageWebContract.Resources,rules=QuickMatch.StageRuleset,action="roll"};
        Check(StageWebContract.Validate(cmd,initial.state)=="","matching independent versions accepted");
        cmd.resources="old";Check(StageWebContract.Validate(cmd,initial.state)!="","stale resources rejected");cmd.resources=StageWebContract.Resources;
        cmd.sessionId="old-room";Check(StageWebContract.Validate(cmd,initial.state)!="","old room rejected");cmd.sessionId=initial.state.sessionId;
        bool Submit(string action){int turn=g.Turn,seat=g.ActiveSeat,from=g.Seats[seat].Node;if(!g.Act(action,10))return false;feed.Record(g,action,turn,seat,from);return true;}
        Check(room.Action(cmd,10,Submit,false).accepted,"same authoritative action path");
        var rolled=feed.Snapshot(room.View(a.token,11),g,11);var batch=timeline.Apply(rolled);
        Check(batch.events.Length==1&&batch.events[0].path.SequenceEqual(g.Path),"event carries exact authority path");
        Check(batch.events[0].raw==2&&batch.events[0].steps==2,"ordinary two means two");
        Check(timeline.Apply(rolled).events.Length==0,"duplicate snapshots never replay");
        Check(timeline.Apply(initial).ignored,"late snapshot cannot rewind");
        Check(timeline.Apply(rolled,true).reset,"background resume uses current snapshot");
        var publicView=feed.Snapshot(room.PublicView(12),g,12);
        Check(publicView.state.hand.Length==0&&publicView.state.token==""&&publicView.decisions.Length==0,"public contains no private state");
        Check(rolled.state.seat==0&&feed.Snapshot(room.View(b.token,12),g,12).state.seat==1,"seats have separate authenticated projections");
        var urgent=new StagePortraitSnapshot{state=new StageView{ok=true,version=rolled.state.version+1,sessionId=rolled.state.sessionId,phase="response",decisionSeat=0,seat=0},events=rolled.events};
        Check(timeline.Apply(urgent).reset,"response preempts old animation immediately");
        var gap=new StagePortraitSnapshot{state=new StageView{ok=true,version=urgent.state.version+1,sessionId=urgent.state.sessionId},events=new[]{new StagePresentationEvent{sequence=500}}};
        Check(timeline.Apply(gap).reset,"history gap restores final positions");
        var restarted=new StagePortraitFeed();var rewind=restarted.Snapshot(room.View(a.token,13),g,13);rewind.state.version=gap.state.version+1;
        Check(timeline.Apply(rewind).reset,"new presentation stream restores even in the same room");
        restarted.Record(g,"dice",g.Turn,g.ActiveSeat,g.Seats[g.ActiveSeat].Node,decisionSeat:1,beforePhase:"dice");
        var afterRestart=restarted.Snapshot(room.View(a.token,14),g,14);afterRestart.state.version=rewind.state.version+1;
        var resumed=timeline.Apply(afterRestart);
        Check(resumed.events.Length==1&&resumed.events[0].decisionSeat==1&&resumed.events[0].beforePhase=="dice","first action after feed reset remains associated and playable");
        var nextRoom=feed.Snapshot(new StageRoom().PublicView(20),null!,20);
        Check(timeline.Apply(nextRoom).reset,"new room resets event cursor");
        Console.WriteLine("Stage Web versions, two seats, exact 2-to-2 path, privacy, dedup, stale state, resume and response preemption PASS");
    }
}
