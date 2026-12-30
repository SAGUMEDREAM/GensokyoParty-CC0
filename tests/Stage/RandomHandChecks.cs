// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GP.Session;

static class RandomHandChecks
{
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static List<string> Pile(QuickMatch game,string name)=>(List<string>)typeof(QuickMatch).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(game)!;
    static string State(QuickMatch g)=>string.Join("|",g.Turn,g.Phase,g.RawDice,g.Steps,g.Message,
        string.Join(",",g.Owners),string.Join(",",g.Levels),string.Join(";",g.Seats.Select(s=>$"{s.Node},{s.Cash},{s.Power},{s.Fame},{string.Join("/",s.Hand)}")));
    static void Conservation(QuickMatch g)
    {
        var cards=Pile(g,"deck").Concat(Pile(g,"discard")).Concat(g.Seats.SelectMany(s=>s.Hand)).ToList();
        var pending=(string)typeof(QuickMatch).GetField("pendingCard",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(g)!;
        if(pending.Length>0)cards.Add(pending);
        Check(cards.Count==20,"stage has exactly 20 card instances");
        foreach(var card in new[]{QuickMatch.Wind,QuickMatch.License,QuickMatch.Charm,QuickMatch.Spark,QuickMatch.Demand,QuickMatch.Barrier})
            Check(cards.Count(c=>c==card)==(card==QuickMatch.Demand||card==QuickMatch.Barrier?4:3),"conserve "+card);
    }
    public static void Run()
    {
        var heroes=new[]{"reimu","sakuya","youmu","yukari"};bool noDemand=false,noBarrier=false,duplicate=false;
        for(int seed=0;seed<64;seed++)
        {
            var game=new QuickMatch(seed,heroes,0,12,true,false,true);
            var replay=new QuickMatch(seed,heroes,0,12,true,false,true);
            Conservation(game);Check(Pile(game,"deck").Count==8,"12 dealt, 8 remain");
            foreach(var seat in game.Seats){Check(seat.Hand.Count==3,"three cards each");noDemand|=!seat.Hand.Contains(QuickMatch.Demand);noBarrier|=!seat.Hand.Contains(QuickMatch.Barrier);duplicate|=seat.Hand.Distinct().Count()<3;}
            long now=0;int actions=0;
            while(!game.Finished)
            {
                string action=game.AiChoice();now+=10;
                Check(game.Act(action,now)&&replay.Act(action,now),"replay accepted action");
                Check(State(game)==State(replay),"seeded stage replay identical");Conservation(game);
                Check(++actions<2500,"match terminates");
            }
        }
        Check(noDemand&&noBarrier&&duplicate,"normal hands are random with duplicates, no guaranteed demand or barrier");
        var fixture=QuickMatch.CreateStageRehearsal("economy",0);
        Check(fixture.Rehearsal&&fixture.Seats[0].Hand.Contains(QuickMatch.Barrier)&&fixture.Seats[1].Hand.Contains(QuickMatch.Demand),"fixed attack and defense isolated to rehearsal");
        Conservation(fixture);
        int shop=Array.FindIndex(fixture.Board,n=>n.Id=="13");
        Check(fixture.Act("upgrade",10),"rehearsal expansion");
        var quote=fixture.PreviewStageBill(0,60);
        Check(quote.sales.SequenceEqual(new[]{shop})&&quote.after==50&&quote.paid==60&&quote.shortfall==0,"bill forecasts exact sale and balance");
        Check(fixture.Act("demand:0",20)&&fixture.Act("pay",30),"execute quoted bill");
        Check(fixture.Seats[0].Cash==quote.after&&fixture.Owners[shop]==-1,"bill forecast agrees with authoritative transfer");
        Console.WriteLine("Stage random 20-card deck, conservation and 64 full seeded replays PASS");
    }
}
