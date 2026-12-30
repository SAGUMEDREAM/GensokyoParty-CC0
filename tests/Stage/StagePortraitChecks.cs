using System;
using System.Linq;
using GP.Session;

static class StagePortraitChecks
{
    public static void Run()
    {
        void Check(bool value,string name){if(!value)throw new Exception("Portrait: "+name);}
        var room=new StageRoom();var feed=new StagePortraitFeed();var claim=room.Claim(room.Code(0),0);
        Check(room.PublicView(0).seat==-1&&room.PublicView(0).actions.Length==0,"public lobby cannot claim or select a hero");
        room.Start(2,0);var g=room.Match;var before=room.View(claim.token,1);
        var cmd=new StageCommand{token=claim.token,version=before.version,decisionId=before.decisionId,requestId="real-roll",action="roll"};
        bool Submit(string action){int turn=g.Turn,seat=g.ActiveSeat,from=g.Seats[seat].Node;if(!g.Act(action,10))return false;feed.Record(g,action,turn,seat,from);return true;}
        var ack=room.Action(cmd,10,Submit,false);Check(ack.accepted,"authority accepts one roll");
        var repeated=room.Action(cmd,11,_=>throw new Exception("Duplicate reached rule engine"),false);
        var view=feed.Snapshot(room.View(claim.token,12),g,12);
        Check(repeated.retry&&view.rolls.Length==1,"retry does not append another roll");
        Check(view.rolls[0].raw==g.RawDice&&view.rolls[0].steps==g.Steps,"phone reports authoritative dice");
        Check(view.state.rules=="stage36-v2.8"&&view.diceBonus==0&&view.rolls[0].steps==view.rolls[0].raw,"phone ordinary die has no fixed bonus");
        Check(view.motion.path.SequenceEqual(g.Path)&&view.motion.from==0,"phone reports exact authoritative route");
        Check(view.board.Length==36&&view.board[0].owner==g.Owners[0]&&view.scores[0].cash==g.Seats[0].Cash,"same board and cash");
        var buying=new QuickMatch(4,new[]{"reimu","sakuya","youmu","yukari"},0,12,true,false,true);
        Check(buying.Act("roll",10),"roll to normal purchase");
        var buy=buying.StageDecisionQuotes(0).Single(q=>q.action=="buy");
        Check(buy.bill.paid==buying.Board[buying.Seats[0].Node].Price&&buy.bill.after==buying.Seats[0].Cash-buy.bill.paid,"shared purchase quote");
        Check(buying.Act("buy",15)&&buying.Seats[0].Cash==buy.bill.after,"quoted purchase equals executed cash");
        foreach(string action in new[]{"license","pass"}){
            var trade=new QuickMatch(9,new[]{"reimu","sakuya","youmu","yukari"},0,12,true,false,true);
            Check(trade.Act("roll",10),"normal trade roll");var quote=trade.StageDecisionQuotes(0).Single(q=>q.action==action);
            Check(trade.Act(action,15)&&trade.Seats[0].Cash==quote.bill.after,"license/pass quote equals executed balance");
        }
        foreach(string defense in new[]{"barrier","pay"}){
            var rehearsal=QuickMatch.CreateStageRehearsal("economy",0);var upgrade=rehearsal.StageDecisionQuotes(0).Single(q=>q.action=="upgrade");
            Check(rehearsal.Act("upgrade",10)&&rehearsal.Seats[0].Cash==upgrade.bill.after,"upgrade quote matches paid amount");
            Check(rehearsal.Act("demand:0",20),"rehearsal demand");var quote=rehearsal.StageDecisionQuotes(0).Single(q=>q.action==defense);
            Check(quote.bill.sales.Length==(defense=="pay"?1:0),"response quote lists forced sale");
            Check(rehearsal.Act(defense,30)&&rehearsal.Seats[0].Cash==quote.bill.after,"response quote equals actual sale/payment");
        }
        var route=QuickMatch.CreateStageRehearsal("route",0);var shortcut=route.StageDecisionQuotes(0).Single(q=>q.action=="short");
        Check(route.Act("short",10)&&route.Seats[0].Node==shortcut.node&&route.MistContributions==2&&route.Seats[0].Cash==shortcut.bill.after+50,"route fee quote excludes separately settled mist reward");
        var publicView=feed.Snapshot(room.PublicView(12),g,12);
        Check(publicView.state.hand.Length==0&&publicView.state.cardHelp.Length==0&&publicView.state.actions.Length==0&&publicView.state.token==""&&publicView.bills.Length==0&&publicView.decisions.Length==0&&publicView.skillReadyRound==0,"public feed has no private cards, actions or credentials");
        room.SetPaused(true);Check(room.PublicView(12).paused&&room.View(claim.token,12).actions.Length==0,"pause suppresses phone commands");
        room.Rebind(0);Check(!room.View(claim.token,12).ok,"rebind invalidates portrait credentials");
        Console.WriteLine("Stage portrait authority, roll retry, public privacy, exact motion, pause and rebind PASS");
    }
}
