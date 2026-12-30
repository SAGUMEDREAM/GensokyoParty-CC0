// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.Text.RegularExpressions;
using GP.Session;

static class EconomySurvey
{
    public static void Run(string[] roles)
    {
        const int games=128;
        var landings=new int[36];
        int buys=0,offers=0,held=0,visits=0,rents=0,rentIncome=0,tolls=0,tollIncome=0,upgrades=0,upgradeWindows=0,famous=0,fame=0,spread=0,cash=0,score=0;
        for(int seed=0;seed<games;seed++){
            var g=new QuickMatch(seed,roles,0);long now=0;
            while(!g.Finished){
                int seat=g.ActiveSeat,turn=g.Turn;
                string a=g.AiChoice();
                if(g.Phase=="buy")offers++;
                if(g.Options.Any(o=>o.Id=="upgrade"||o.Id.StartsWith("invest:")))upgradeWindows++;
                if(!g.Act(a,++now))throw new Exception("Survey action rejected");
                if(a=="buy"||a=="license"){buys++;held+=19-turn;}
                for(int s=0;s<g.Path.Count;s++){
                    int node=g.Path[s];
                    if(s==g.Path.Count-1&&g.Phase!="route")landings[node]++;
                    else if(g.Owners[node]>=0&&g.Owners[node]!=seat)visits++;
                }
                var rent=Regex.Match(g.Message,@"支付\S+?租金 (\d+)币");
                if(rent.Success){rents++;rentIncome+=int.Parse(rent.Groups[1].Value);}
                var fee=Regex.Match(g.Message,@"过店费 (\d+)币");
                if(fee.Success){tolls++;tollIncome+=int.Parse(fee.Groups[1].Value);}
            }
            upgrades+=g.Upgrades;famous+=g.Seats.Count(s=>s.Fame>0);fame+=g.Seats.Sum(s=>s.Fame);
            cash+=g.Seats.Sum(s=>s.Cash);score+=Enumerable.Range(0,4).Sum(g.Score);
            spread+=Enumerable.Range(0,4).Max(g.Score)-Enumerable.Range(0,4).Min(g.Score);
        }
        Console.WriteLine($"survey seeds 0..127; buys {buys}/{offers}; holding remaining player-turns {(double)held/buys:F2}; intermediate rival visits {visits}; landing-rents {rents} coins {rentIncome}; pass fees {tolls} coins {tollIncome}; upgrades {upgrades}/{upgradeWindows} action windows; fame seats {famous} points {fame}; final cash/seat {cash/512.0:F1} score/seat {score/512.0:F1} first-last gap/game {spread/128.0:F1}");
        Console.WriteLine("landings in ring order: "+string.Join(",",landings));
        double[] wins=new double[3];int[] points=new int[3];
        for(int seed=0;seed<games;seed++)for(int focal=0;focal<4;focal++)for(int style=0;style<3;style++){
            var g=new QuickMatch(seed,roles,0);long now=0;
            while(!g.Finished){
                string action=g.AiChoice();
                if(g.ActiveSeat==focal&&style>0){
                    if(action.StartsWith("invest:"))action="roll";
                    if(action=="upgrade"||(style==2&&g.Phase=="buy"))action="pass";
                }
                if(!g.Act(action,++now))throw new Exception("Invalid strategy decision");
            }
            if(g.Rank(focal)==1)wins[style]+=1.0/Enumerable.Range(0,4).Count(i=>g.Rank(i)==1);
            points[style]+=g.Score(focal);
        }
        for(int style=0;style<3;style++)
            Console.WriteLine($"strategy {style} (0 normal, 1 buy only, 2 no buying), rotated focal seat: first share {wins[style]/512:P1}, score {points[style]/512.0:F1}");
    }
}
