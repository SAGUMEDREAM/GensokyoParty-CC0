// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using GP.Session;
using GP.Domain;

static class Program
{
    static readonly string[] Roles={"reimu","youmu","yukari","sakuya"};
    static void Check(bool pass,string message){if(!pass)throw new Exception(message);}
    static void BoardChecks(){
        var nodes=QuickBoard.Nodes;
        Check(nodes.Length==36&&QuickBoard.Graph.Edges.Count==39,"board size");
        Check(nodes.Select(n=>(n.X,n.Z)).Distinct().Count()==36,"unique coordinates");
        Check(nodes.Where(n=>!n.Id.StartsWith("N")).Select(n=>n.Id).SequenceEqual(Enumerable.Range(0,24).Select(i=>i.ToString("00"))),"legacy order");
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"economy-v06.json")));
        foreach(var rule in doc.RootElement.GetProperty("properties").EnumerateArray()){
            var n=nodes.Single(t=>t.Id==rule.GetProperty("node").GetString());
            Check(n.Price==rule.GetProperty("price").GetInt32()&&n.BaseRent==rule.GetProperty("rent").GetInt32()&&n.Name==rule.GetProperty("name").GetString()&&n.Region==rule.GetProperty("region").GetString(),"baseline property");
        }
        var edges=QuickBoard.Graph.Edges.Select(e=>(a:nodes.Single(n=>n.Id==e.FromNodeId),b:nodes.Single(n=>n.Id==e.ToNodeId),e)).ToArray();
        foreach(var edge in edges){
            int dx=edge.a.X-edge.b.X,dz=edge.a.Z-edge.b.Z;
            Check(dx*dx+dz*dz==64,"eight metres");
            Check(QuickBoard.Graph.Step(edge.a.Id,1,edge.e.Id,true).Arrived,"edge reachability");
            Check(QuickBoard.Graph.Step(edge.a.Id,1,edge.e.Id,false).Accepted==(edge.e.Kind==EdgeKind.Main),"closed shortcut filter");
            foreach(var other in edges){
                if(other.a==edge.a||other.a==edge.b||other.b==edge.a||other.b==edge.b)continue;
                Check(Math.Max(edge.a.X,edge.b.X)<Math.Min(other.a.X,other.b.X)||Math.Min(edge.a.X,edge.b.X)>Math.Max(other.a.X,other.b.X)||Math.Max(edge.a.Z,edge.b.Z)<Math.Min(other.a.Z,other.b.Z)||Math.Min(edge.a.Z,edge.b.Z)>Math.Max(other.a.Z,other.b.Z),"crossing "+edge.e.Id);
            }
        }
    }
    static string Signature(QuickMatch g)=>string.Join(";",g.Seats.Select((s,i)=>string.Join("/",s.Node,s.Cash,s.Debt,s.Power,s.Fame,g.Score(i),g.Rank(i),string.Join(",",s.Hand))))+"|"+string.Join(",",g.Owners)+"|"+string.Join(",",g.Levels);
    static int Main(){
        BoardChecks(); EconomySurvey.Run(Roles); LengthSurvey.Run(Roles);
        var actions=new HashSet<string>();var events=new HashSet<string>();var windows=new HashSet<string>();
        var data=new List<int[]>();var examples=new Dictionary<string,int>();
        for(int seed=0;seed<128;seed++){
            var g=new QuickMatch(seed,Roles,0);
            var replay=new QuickMatch(seed,Roles,0);
            long now=0;int decisions=0,skills=0,cards=0,skillWindows=0,cardWindows=0;
            int turnNumber=-1,tollsAtStart=0;
            while(!g.Finished){
                if(turnNumber!=g.Turn){turnNumber=g.Turn;tollsAtStart=g.TollPayments;}
                var options=g.Options.Select(x=>x.Id.Split(':')[0]).ToArray();
                bool isSkill(string id)=>new[]{"gap","minus","plus","reimu","youmu"}.Contains(id);
                bool isCard(string id)=>new[]{"wind","spark","license","charm"}.Contains(id);
                if(options.Any(isSkill))skillWindows++;
                if(options.Any(isCard))cardWindows++;
                foreach(var opt in options)windows.Add(opt);
                string action=g.AiChoice();
                string key=action.Split(':')[0];
                if(isSkill(key))skills++;
                if(isCard(key))cards++;
                int oldToll=g.TollPayments,oldFees=g.TollRevenue;
                int old=g.Turn;long deadline=g.DeadlineMs;
                int actor=g.ActiveSeat,round=g.Round,oldNode=g.Seats[actor].Node,oldCash=g.Seats[actor].Cash,raw=g.RawDice;
                int oldRent=g.Rent(oldNode),oldPower=g.Seats[actor].Power,oldOwner=g.Owners[oldNode];
                int ownerCash=oldOwner<0?0:g.Seats[oldOwner].Cash;
                if(options.Any(isSkill))Check(round>=g.Seats[actor].ReadyRound,"cooldown offered");
                Check(!g.Act("invalid",now)&&!g.Act(action,deadline-2000),"invalid/late accepted");
                now+=100;
                Check(g.Act(action,now)&&replay.Act(action,now),"legal action rejected");
                Check(g.Message==replay.Message&&Signature(g)==Signature(replay),"determinism");
                int feeCount=g.TollPayments-oldToll,feeCoins=g.TollRevenue-oldFees;
                Check(g.TollPayments-tollsAtStart<=1,"one toll per whole turn including junctions");
                Check(feeCount>=0&&feeCount<=1&&feeCoins>=0&&feeCoins<=40,"pass fee cap per action");
                if(key=="invest"){
                    int target=int.Parse(action.Substring(7));
                    int cost=Economy.UpgradePrice(QuickBoard.Nodes[target].Price,g.Levels[target]-1);
                    Check(g.Owners[target]==actor&&oldCash-g.Seats[actor].Cash==cost,"investment authority and cost");
                    Check(g.Phase=="roll"&&g.Options.All(o=>o.Id=="roll"),"investment shares active slot");
                }
                if(isSkill(key))Check(g.Seats[actor].ReadyRound==round+2,"one personal turn cooldown");
                if(key=="gap")Check(g.Path.Count==int.Parse(action.Substring(4))&&g.RawDice==0,"fixed main-only teleport distance");
                if(key=="plus"||key=="minus")Check(g.Steps==raw+2+(key=="plus"?1:-1),"modified raw die before bonus");
                if(key=="wind"||key=="spark"){
                    Check(g.Seats[actor].Power==oldPower-(key=="wind"?1:3),"pre-roll card cost");
                    Check(g.Options.All(o=>o.Id=="roll"),"one active action");
                }
                if(key=="charm"||key=="youmu"){
                    int rentAfter=oldRent-oldRent*(key=="youmu"?40:30)/100;
                    Check(g.Seats[actor].Cash==Math.Max(0,oldCash-rentAfter),"discounted rent");
                    int nextIncome=!g.Finished&&g.ActiveSeat==oldOwner?100:0;
                    Check(g.Seats[oldOwner].Cash==ownerCash+rentAfter+nextIncome,"landlord credited");
                }
                if(key=="license")Check(oldCash-g.Seats[actor].Cash==QuickBoard.Nodes[oldNode].Price-QuickBoard.Nodes[oldNode].Price/10,"discount purchase");
                if(key=="reimu")Check(g.Seats[actor].Cash==oldCash&&g.Seats[actor].Power==oldPower-2,"event ward cost and exemption");
                if(g.LastEvent.Length>0){events.Add(g.LastEvent);examples.TryAdd(g.LastEvent,seed);}
                actions.Add(key);examples.TryAdd(key,seed);
                Check(old!=g.Turn||g.DeadlineMs==deadline,"extended turn");
                Check(g.Seats.All(s=>s.Cash>=0&&s.Debt>=0&&s.Power>=0&&s.Power<=5&&s.Hand.Count<=3),"resources");
                Check(++decisions<=150,"stuck");
            }
            Check(g.Turn==20&&g.Seats.Select((s,i)=>g.Rank(i)).Contains(1),"settlement");
            data.Add(new[]{seed,g.Purchases,g.RentPayments,g.Upgrades,g.Seats.Count(s=>s.Fame>0),skillWindows,cardWindows,skills,cards,g.MistContributions,decisions});
        }
        var timeout=new QuickMatch(17,Roles,0,false);
        for(int turn=0;turn<20;turn++){
            long deadline=timeout.DeadlineMs;timeout.Timeout(deadline-2001);
            Check(timeout.Turn==turn,"early timeout");
            timeout.Timeout(deadline-2000);Check(timeout.Turn==turn+1,"timeout did not complete exactly one seat");
        }
        Check(timeout.Finished,"timeout terminal");
        // Adversarial play varies legal choices and paths; do not mix these seeds into the 128 AI balance runs.
        var needed=new[]{"upgrade","replace"};
        foreach(int seed in new[]{361,2672}){
            var g=new QuickMatch(seed,Roles,0); var picker=new Random(seed);long now=0;
            while(!g.Finished){
                var legal=g.Options.Where(o=>!o.Id.StartsWith("invest:")).ToList();
                var action=legal.FirstOrDefault(o=>needed.Contains(o.Id.Split(':')[0]));
                string id=action!=null?action.Id:(g.Phase=="buy"?g.AiChoice():legal[picker.Next(legal.Count)].Id);
                Check(g.Act(id,++now),"coverage action");
                string key=id.Split(':')[0];actions.Add(key);examples.TryAdd(key,seed);
            }
        }
        Check(events.Count==6,"six events");
        foreach(string key in new[]{"gap","plus","minus","reimu","youmu","wind","license","spark","charm","donate","short","upgrade","replace","invest"})
            Check(actions.Contains(key),"missing effect "+key);
        Console.WriteLine("128 fixed seeds / four seats / five rounds, deterministic replay + late/invalid + full timeout: PASS");
        string[] cols={"seed","purchases","rents","upgrades","nonzeroFameSeats","skillWindows","cardWindows","skillsUsed","cardsUsed","mistContributions","decisions"};
        for(int i=1;i<cols.Length;i++){
            var v=data.Select(row=>row[i]).OrderBy(n=>n).ToArray();
            Console.WriteLine($"{cols[i]}: min={v[0]} p50={v[63]} p90={v[115]} max={v[127]} mean={v.Average():F2}");
        }
        Console.WriteLine("First coverage seed: "+string.Join(", ",examples.Select(x=>x.Key+"="+x.Value)));
        Console.WriteLine("Observed windows: "+string.Join(",",windows));
        Console.WriteLine(string.Join(",",cols));foreach(var row in data)Console.WriteLine(string.Join(",",row));
        return 0;
    }
}



