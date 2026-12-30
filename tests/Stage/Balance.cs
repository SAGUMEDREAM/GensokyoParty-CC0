// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GP.Domain;
using GP.Session;

// Isolated candidate survey. No candidate values are loaded by the shipped rules.
static class StageBalance
{
    public static void Run()
    {
        var rows=new List<string>{"startingCash,seed,purchases,upgrades,tolls,rents,attacks,defenses,liquidations,deliveries,firstEliminatedRound"};
        foreach(int cash in new[]{520,540,560}){
            double buys=0,upgrades=0,tolls=0,rents=0,attacks=0,defenses=0,deliveries=0;int withoutBankruptcy=0;
            for(int seed=0;seed<128;seed++){
                var g=new QuickMatch(seed,new[]{"reimu","sakuya","youmu","yukari"},0,12,true,false,true);
                foreach(var seat in g.Seats)typeof(QuickSeat).GetField("Wallet",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(seat,new Wallet(seat.Cash+cash-540,0));
                long now=0;int decisions=0;
                while(!g.Finished){now+=25;if(!g.Act(g.AiChoice(),now)||++decisions>2500)throw new Exception("candidate did not complete");if(g.Phase=="roll")now=g.DeadlineMs-QuickMatch.BudgetMs+25;}
                int first=Enumerable.Range(0,4).Select(g.EliminatedTurn).Where(t=>t>=0).DefaultIfEmpty(-1).Min();if(first<0)withoutBankruptcy++;
                rows.Add(string.Join(",",cash,seed,g.Purchases,g.Upgrades,g.TollPayments,g.RentPayments,g.Attacks,g.Defenses,g.Liquidations,g.Deliveries,first<0?-1:first/4+1));
                buys+=g.Purchases;upgrades+=g.Upgrades;tolls+=g.TollPayments;rents+=g.RentPayments;attacks+=g.Attacks;defenses+=g.Defenses;deliveries+=g.Deliveries;
            }
            Console.WriteLine($"cash={cash}: buys={buys/128:F2}, upgrades={upgrades/128:F2}, tolls={tolls/128:F2}, rents={rents/128:F2}, attacks={attacks/128:F2}, defenses={defenses/128:F2}, deliveries={deliveries/128:F2}, no-bankruptcy={withoutBankruptcy}/128");
        }
        File.WriteAllLines("planning/evidence/StageV21/balance-candidates.csv",rows);
        Console.WriteLine("Candidate survey PASS. Shipped starting cash remains 540 plus 15 per later seat; human playtest required before balance changes.");
    }
}
