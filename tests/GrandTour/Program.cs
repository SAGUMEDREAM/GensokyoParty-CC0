// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Session;

static class GrandTourRegression
{
    static readonly string[] Characters={"reimu","sakuya","youmu","yukari"};
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static string Fingerprint(QuickMatch m) => string.Join("|",m.Turn,m.Round,m.Phase,m.Revision,m.Message,m.RawDice,m.Remaining,m.IncidentName,m.IncidentProgress,string.Join(",",m.DiscoveredNodes.OrderBy(i=>i)),string.Join(",",m.DiscoveredInteractions.OrderBy(i=>i)),
        string.Join(",",m.Owners),string.Join(",",m.Levels),string.Join("/",m.Options.Select(x=>x.Id+":"+x.Label)),
        string.Join("/",m.Seats.Select((s,i)=>string.Join(",",s.Character,s.Node,s.Cash,s.Debt,s.Fame,s.Power,s.ReadyRound,string.Join("+",s.Hand),m.Score(i),m.HasWorkshopVoucher(i),m.SpringPower(i),m.Heat(i)))));
    static void Geometry()
    {
        var board=GrandTourBoard.Nodes;
        Check(board.Length==96 && board.Select(n=>n.Id).Distinct().Count()==96,"world node identity");
        foreach(int first in new[]{0,72,84}){
            var visited=new HashSet<int>();
            var todo=new Stack<int>();todo.Push(first);
            while(todo.Count>0){
                int i=todo.Pop();if(!visited.Add(i))continue;
                foreach(int dest in new[]{board[i].Next,board[i].Shortcut}.Where(n=>n>=0)){
                    Check((i<72)==(dest<72) && (i<84)==(dest<84),"physical edge crossed realms");
                    var a=board[i];var b=board[dest];
                    Check((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z)==64,"edge length "+a.Id+" "+b.Id);
                    Check(GrandTourBoard.Graph.Step(a.Id,1,"e"+a.Id+"_"+b.Id,true).Accepted,"graph rejects "+a.Id);
                    todo.Push(dest);
                }
            }
            Check(visited.Count==(first==0?72:12),"unreachable nodes");
        }
    }
    static void Main(string[] args)
    {
        if(args.Contains("--proofseed")){
            for(int seed=0;seed<30;seed++){
                var g=new QuickMatch(seed,Characters,0,12,true,true);long t=0;
                string trace=""; bool asset=false;
                while(!g.Finished){
                    int player=g.ActiveSeat, round=g.Round;
                    string a=g.AiChoice();
                    if(a=="enter"||a=="return")trace+=$" R{round} S{player}:{a}";
                    g.Act(a,++t); if(g.Owners.Skip(72).Any(o=>o>=0))asset=true;
                }
                if(asset && trace.Contains("return"))Console.WriteLine($"{seed} {g.IncidentName} {trace} points={g.IncidentProgress}");
            }return;
        }
        if(args.Contains("--economy")){ TourEconomySurvey.Run();return;}
        Geometry();
        const string prior="GPGT-1\n47281171 16 1\nreimu sakuya youmu yukari\n13043\n1728 roll\n4070 main\n";
        var old=QuickMatch.LoadGrandTour(prior,20000);
        Check(old.Seats[0].Node==6 && old.Phase=="buy" && old.SaveGrandTour(20000)==prior,"V1.3 native journal compatibility");
        var commissions=new HashSet<string>();
        var activeIncidents=new HashSet<string>();
        var solved=new HashSet<string>();
        int netherEntries=0,netherReturns=0,visits=0; var done=new HashSet<string>();
        int entered=0,returned=0,realEstate=0,expired=0,replayed=0,timeouts=0;
        double scoreGap=0;
        for(int seed=0;seed<128;seed++)
        {
            int limit=new[]{12,16,20}[seed%3];
            var m=new QuickMatch(seed,Characters,0,limit,true,true);
            long t=0;
            for(int actions=0;!m.Finished;actions++){
                Check(actions<1400,"phase loop");
                t++;
                var opts=m.Options;
                int seat=m.ActiveSeat;
                if(m.Phase=="commission")commissions.Add(m.Board[m.Seats[seat].Node].Id);
                if(m.IncidentActive)activeIncidents.Add(m.IncidentName);
                string choice=m.AiChoice();
                if(m.Phase=="route" && seed%2==0)choice=(seed+m.Turn+actions)%3==0?"main":"short";
                if(opts.Any(o=>o.Id=="enter"))choice="enter";
                if(opts.Any(o=>o.Id=="return")&&(seed+m.Turn)%3==0)choice="return";
                Check(opts.Any(o=>o.Id==choice),"AI proposed illegal action "+choice);
                if(seed%16==0 && actions%23==3 && m.Phase!="gateway"){
                    t=m.DeadlineMs;m.Timeout(t);timeouts++;continue;
                }
                int beforeNode=m.Seats[seat].Node;
                long revision=m.Revision;
                Check(m.Act(choice,t,revision),"legal command failed "+choice);
                if(choice.StartsWith("visit:"))visits++;
                if(choice=="enter" || choice=="return"){
                    if(choice=="enter"){entered++;if(beforeNode==71)netherEntries++;Check(m.Seats[seat].Node==(beforeNode==71?84:72),"entry destination");}
                    else {returned++;if(beforeNode>=84)netherReturns++;Check(m.Seats[seat].Node==(beforeNode>=84?71:62),"return destination");}
                    Check(!m.Act(choice,t,revision),"duplicate travel");
                    if(replayed<100){
                        string save=m.SaveGrandTour(t+1);var copy=QuickMatch.LoadGrandTour(save,1000);
                        Check(Fingerprint(copy)==Fingerprint(m) && copy.SaveGrandTour(1000)==save,"travel replay divergence");
                        m=copy;t=1000;replayed++;
                    }
                }
            }
            Check(m.Turn==4*limit,"early ending");
            done.UnionWith(m.DiscoveredInteractions);
            scoreGap+=m.Seats.Select((s,i)=>m.Score(i)).Max()-m.Seats.Select((s,i)=>m.Score(i)).Min();
            if(m.Owners.Skip(72).Any(i=>i>=0))realEstate++;
            if(m.IncidentProgress==3)solved.Add(m.IncidentName);
            else if(m.IncidentName!="红雾"&&!m.IncidentActive)expired++;
            var loaded=QuickMatch.LoadGrandTour(m.SaveGrandTour(t),0);
            Check(Fingerprint(m)==Fingerprint(loaded),"result replay divergence, seed "+seed);
            var fresh=new QuickMatch(seed,Characters,0,limit,true,true);
            Check(fresh.Turn==0 && fresh.Owners.All(o=>o==-1) && fresh.Seats.All(s=>s.Node==0),"restart carried state");
        }
        Check(entered>0 && returned>0 && realEstate>0 && timeouts>0 && replayed>0,"insufficient travel/timeout coverage");
        Check(visits>0 && netherEntries>0 && netherReturns>0 && done.Contains("N06") && done.Contains("U02"),"new itinerary coverage");
        Console.WriteLine($"Visits {visits}, Netherworld entries {netherEntries}, returns {netherReturns}, completed commissions {string.Join(",",done.OrderBy(i=>i))}");
        Check(commissions.Count==GrandTourBoard.Nodes.Count(n=>QuickMatch.CommissionTitle(n.Id).Length>0) && activeIncidents.Count==3 && expired>0,"incomplete commission/incident coverage");
        foreach(int limit in new[]{5,8,10}){
            var legacy=new QuickMatch(25,Characters,0,limit);
            long t=0;
            while(!legacy.Finished){Check(!legacy.GrandTour && legacy.Board.Length==36,"legacy topology");Check(legacy.Act(legacy.AiChoice(),++t),"legacy action");}
            Check(legacy.Turn==4*limit,"legacy turn limit");
        }
        Console.WriteLine($"128 seeded grand tours completed (12 / 16 / 20 rounds). Mean score gap {scoreGap/128:F1}. 36-node control: 5/8/10 rounds passed.");
        Console.WriteLine($"Validated 72 surface + 12 underground + 12 Netherworld nodes; visited {commissions.Count} commission sites. {entered} entries, {returned} returns, {realEstate} matches ended owning underground assets.");
        Console.WriteLine($"128 result replays, {replayed} travel replays, {timeouts} timeout actions. Active: {string.Join(" / ",activeIncidents)}; early resolutions: {string.Join(" / ",solved)}; expired: {expired}.");
    }
}



