// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using GP.Session;

internal static class TourEconomySurvey
{
    public static void Run()
    {
        Console.WriteLine("128 identical seeds per configuration; default AI without route overrides. Mean per match unless stated.");
        Console.WriteLine("nodes/rounds | land rent+passing fees (times/round) | purchases | upgrades | final cash / fame (per seat) | score gap | entries/returns | decisions/turn");
        foreach(int limit in new[]{5,8,10,12,16,20}){
            bool tour=limit>=12;
            long collections=0,buys=0,upgrades=0,cash=0,fame=0,gap=0,entries=0,returns=0,actions=0;
            for(int seed=0;seed<128;seed++){
                var game=new QuickMatch(seed,new[]{"reimu","sakuya","youmu","yukari"},0,limit,true,tour);
                long tick=0;
                while(!game.Finished){
                    string action=game.AiChoice();
                    if(action=="enter")entries++;
                    if(action=="return")returns++;
                    if(!game.Act(action,++tick))throw new Exception("AI option rejected "+action);
                }
                actions+=tick; collections+=game.RentPayments+game.TollPayments;buys+=game.Purchases;upgrades+=game.Upgrades;
                cash+=game.Seats.Sum(s=>s.Cash); fame+=game.Seats.Sum(s=>s.Fame);
                var scores=Enumerable.Range(0,4).Select(game.Score).ToArray();gap+=scores.Max()-scores.Min();
            }
            Console.WriteLine($"{(tour?72:36)}/{limit} | {collections/(128.0*limit):F2} | {buys/128.0:F2} | {upgrades/128.0:F2} | {cash/512.0:F1} / {fame/512.0:F2} | {gap/128.0:F1} | {entries}/{returns} | {actions/(512.0*limit):F2}");
        }
    }
}
