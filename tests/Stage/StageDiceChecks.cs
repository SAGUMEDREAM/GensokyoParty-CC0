using System;
using System.Linq;
using System.Reflection;
using GP.Session;

static class StageDiceChecks
{
    static readonly string[] Heroes={"reimu","sakuya","youmu","yukari"};
    static void Check(bool ok,string message){if(!ok)throw new Exception("Stage D6: "+message);}
    static void Set(object value,string property,object data)=>value.GetType().GetProperty(property,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(value,data);
    static int Destination(QuickMatch game,int steps){int node=0;for(int i=0;i<steps;i++)node=game.Board[node].Next;return node;}
    public static void Run()
    {
        var seen=new bool[7];bool rerolled=false;
        for(int seed=0;seed<128;seed++){
            var game=new QuickMatch(seed,Heroes,0,12,false,false,true);
            game.Seats[0].Hand.Clear();
            Check(game.Act("roll",10),"ordinary roll accepted");
            if(!seen[game.RawDice])Console.WriteLine("Stage authority sample seed="+seed+" face="+game.RawDice);
            seen[game.RawDice]=true;
            Check(game.Steps==game.RawDice,"ordinary face "+game.RawDice+" moved "+game.Steps);
            Check(game.Path.Count==game.RawDice&&game.Seats[0].Node==Destination(game,game.RawDice),"actual main-road path matches face");
            var automatic=new QuickMatch(seed,Heroes,0,12,false,false,true);
            automatic.Timeout(automatic.DeadlineMs-2000);
            Check(automatic.RawDice==game.RawDice&&automatic.Steps==game.RawDice&&automatic.Seats[0].Node==game.Seats[0].Node,"timeout uses same dice and destination");
            var wind=new QuickMatch(seed,Heroes,0,12,false,false,true);
            wind.Seats[0].Hand.Clear();wind.Seats[0].Hand.Add(QuickMatch.Wind);
            Check(!wind.Act("wind",5)&&wind.Act("roll",10)&&wind.Phase=="dice"&&wind.RawDice==game.RawDice,"wind waits until the face is known");
            Check(wind.Options.Select(o=>o.Id).SequenceEqual(new[]{"dice","reroll"}),"wind offers keep or reroll only");
            Check(wind.Act("reroll",10)&&wind.Steps==wind.RawDice&&wind.Path.Count==wind.Steps,"the second face is walked");
            // The landing may draw another card, so look for the spent one on the discard pile.
            Check(((System.Collections.Generic.List<string>)typeof(QuickMatch).GetField("discard",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(wind)!).Contains(QuickMatch.Wind),"rerolling spends the card");
            rerolled|=wind.RawDice!=game.RawDice;
            var old=new QuickMatch(seed,Heroes,0,5,false);
            Check(old.Act("roll",10)&&old.Steps==old.RawDice+2&&old.Path.Count==old.Steps,"old Quick36 keeps D6+2");
        }
        Check(Enumerable.Range(1,6).All(i=>seen[i]),"all six authoritative faces exercised");
        Check(rerolled,"rerolling draws a fresh face");
        foreach(int raw in Enumerable.Range(1,6))foreach(string action in new[]{"dice","plus","minus"}){
            if(raw==6&&action=="plus"||raw==1&&action=="minus")continue;
            var game=new QuickMatch(21,Heroes,0,12,false,false,true);
            Set(game.Seats[0],"Character","sakuya");Set(game,"Phase","dice");Set(game,"RawDice",raw);
            int steps=raw+(action=="plus"?1:action=="minus"?-1:0);
            var option=game.Options.Single(o=>o.Id==action);
            Check(option.Label.EndsWith(game.Board[Destination(game,steps)].Name),"modified landing preview");
            Check(game.Act(action,10)&&game.Steps==steps&&game.Path.Count==steps&&game.Seats[0].Node==Destination(game,steps),"kept/modified face drives exact path");
        }
        Console.WriteLine("Stage D6 all six faces, actual paths, timeout, skill/card modifiers and legacy isolation PASS");
    }
}
