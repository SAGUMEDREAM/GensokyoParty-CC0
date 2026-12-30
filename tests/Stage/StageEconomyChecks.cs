// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.Reflection;
using GP.Domain;
using GP.Session;

// stage36-v2.6: seat purses, the smaller wage, two rent rises and help for the trailing seat.
static class StageEconomyChecks
{
    static readonly string[] Heroes={"reimu","sakuya","youmu","yukari"};
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
    static void Set(QuickMatch game,string name,object value)
    {
        var property=typeof(QuickMatch).GetProperty(name,BindingFlags.Public|BindingFlags.Instance);
        if(property!=null)property.SetValue(game,value);
        else typeof(QuickMatch).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(game,value);
    }
    static void Cash(QuickMatch game,int seat,int amount)=>
        typeof(QuickSeat).GetField("Wallet",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(game.Seats[seat],new Wallet(amount,0));
    static QuickMatch Stage()=>new QuickMatch(21,Heroes,0,12,true,false,true);
    static int At(QuickMatch game,string id)=>Array.FindIndex(game.Board,n=>n.Id==id);

    // Seat 3 passes on an empty shop in the given round, so seat 0 opens the next one.
    static QuickMatch NextRound(int round,int[] cash)
    {
        var game=Stage();int shop=At(game,"20");
        Set(game,"Turn",(round-1)*4-1);Set(game,"Phase","buy");
        for(int i=0;i<4;i++)Cash(game,i,cash[i]);
        typeof(QuickSeat).GetProperty("Node")!.SetValue(game.Seats[3],shop);
        Check(game.Act("pass",10)&&game.Round==round&&game.ActiveSeat==0,"round "+round+" opens with seat A");
        return game;
    }
    public static void Run()
    {
        var start=Stage();
        // Seat A has already drawn its first wage when the match opens.
        Check(start.Seats.Select(s=>s.Cash).SequenceEqual(new[]{600,555,570,585}),"later seats start 15 richer each, wage is 60");

        int[] behind={100,300,300,300},ahead={300,100,300,300};
        Check(NextRound(5,behind).Seats[0].Cash==160,"no help before round six");
        Check(NextRound(6,behind).Seats[0].Cash==220,"the trailing seat draws 120 from round six");
        Check(NextRound(6,ahead).Seats[0].Cash==360,"other seats still draw 60");

        // 商业街 rents 30 on the board.
        foreach(var (round,expected) in new[]{(1,52),(5,52),(6,78),(9,78),(10,131),(12,131)}){
            var game=Stage();int shop=At(game,"01"),alone=At(game,"02");
            Set(game,"Turn",(round-1)*4);game.Owners[shop]=1;game.Levels[shop]=1;
            Check(game.SiteRent(shop)==expected&&game.Rent(shop)==expected,"rent in round "+round);
            Check(game.SiteRent(alone)>0&&game.Rent(alone)==0,"unowned land quotes a rent but charges none");
        }
        var peak=Stage();int grand=At(peak,"20"),gate=At(peak,"19");
        peak.Owners[grand]=peak.Owners[gate]=1;peak.Levels[grand]=3;
        Check(peak.Rent(grand)==250,"early rents keep the 250 ceiling");
        Set(peak,"Turn",20);Check(peak.Rent(grand)==375,"the ceiling rises with the market");
        Set(peak,"Turn",36);Check(peak.Rent(grand)==625,"the ceiling peaks with the market");

        foreach(bool tour in new[]{false,true}){
            var old=new QuickMatch(21,Heroes,0,tour?12:10,true,tour);int shop=Array.FindIndex(old.Board,n=>n.Price>0);
            old.Owners[shop]=1;old.Levels[shop]=1;Set(old,"Turn",36);
            Check(old.SiteRent(shop)==old.Board[shop].BaseRent&&old.Rent(shop)==old.Board[shop].BaseRent,"other modes keep their rents");
            Check(old.Seats[0].Cash==1100&&old.Seats[3].Cash==1000,"other modes keep their purse and wage");
        }
        Console.WriteLine("Stage economy v2.6 checks PASS");
    }
}
