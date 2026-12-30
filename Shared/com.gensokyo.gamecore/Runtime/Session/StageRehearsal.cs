// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using GP.Domain;
namespace GP.Session
{
    public sealed partial class QuickMatch
    {
        public bool Rehearsal { get; private set; }
        // Explicit mid-match rehearsal fixtures, isolated from normal starts and seeded statistics.
        public static QuickMatch CreateStageRehearsal(string scenario,long now)
        {
            var g=new QuickMatch(21,new[]{"reimu","sakuya","youmu","yukari"},now,12,true,false,true){Rehearsal=true};
            for(int i=0;i<4;i++){g.deck.AddRange(g.Seats[i].Hand);g.Seats[i].Hand.Clear();}
            for(int i=0;i<4;i++){
                g.deck.Remove(Demand);g.deck.Remove(Barrier);
                g.Seats[i].Hand.Add(Demand);g.Seats[i].Hand.Add(Barrier);
            }
            for(int i=0;i<4;i++)g.Seats[i].Hand.Add(Pop(g.deck));
            int Node(string id)=>Array.FindIndex(g.Board,n=>n.Id==id);
            g.Turn=44;
            for(int i=0;i<4;i++)g.Seats[i].Wallet=new Wallet(i==0?110:0,0);
            int shop=Node("13");g.Owners[shop]=0;g.Levels[shop]=1;g.paid[shop]=140;g.acquired[shop]=++g.purchaseOrder;
            g.Seats[0].Node=shop;g.Phase="upgrade";
            for(int i=1;i<4;i++)g.Seats[i].Node=Node("12");
            if(scenario=="route"){
                g.Turn=4;g.Seats[0].Node=Node("03");g.Seats[0].Wallet=new Wallet(230,0);g.Seats[0].Power=1;
                g.Seats[0].Hand.Clear();g.Seats[0].Hand.Add(License);g.Phase="route";g.RawDice=4;g.Steps=g.Remaining=4;
                g.contribution[1]=true;
            }
            if(scenario=="heat"||scenario=="flower"){
                g.Turn=8;g.Phase="roll";g.commission[0]=scenario=="heat"?1:3;g.Seats[0].Character="yukari";g.Seats[0].Power=5;
                g.Seats[0].Node=Node(scenario=="heat"?"10":"13");g.StageWaypoint(g.Seats[0].Node);
            }
            if(scenario=="last"){
                g.Turn=45;g.Phase="roll";g.Seats[0].Wallet=new Wallet(40,0);g.Seats[0].Hand.Clear();
                g.Owners[shop]=-1;g.Levels[shop]=g.paid[shop]=g.acquired[shop]=0;
                g.eliminatedOn[2]=43;g.eliminatedOn[3]=44;
            }
            g.Message="定向彩排局面 · "+(scenario=="last"?"两席已出局，灵梦40币无店无结界；咲夜持追讨符":scenario=="route"?"第2轮岔路，调查或买馆前商亭":scenario=="heat"||scenario=="flower"?g.CommissionStatus(0):"最后一轮：灵梦110币，竹林小径一级。扩建后，对手持追讨符");
            return g;
        }
    }
}
