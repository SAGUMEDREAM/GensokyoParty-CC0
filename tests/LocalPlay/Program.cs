// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using GP.Domain;
using GP.Session;

internal static class Program
{
    private static int checks;
    private static readonly PropertyDefinition[] Content = ReadContent();
    private static readonly BoardGraph Board = ReadBoard();
    private static void Check(bool value, string why) { checks++; if(!value)throw new Exception(why); }
    private static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--balance-128")) { BalanceSample(); return 0; }
            EconomyBoundaries(); YoumuIdentity(); YoumuDefense(); FullMatchesAndReplay(); TimeoutAndRejection(); Ranking();
            Console.WriteLine($"PASS LocalPlay: {checks} assertions; 1024 full deterministic matches + replay, economy, timeout, restart and ranking");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    private static void BalanceSample()
    {
        Console.WriteLine("seed,buys,rents,upgrades,seatsWithFame,skillWindows,routeChoices");
        for (int seed = 0; seed < 128; seed++)
        {
            var game = New(seed);
            long now = 0;
            int buys = 0, rents = 0, upgrades = 0, skills = 0, routes = 0;
            while (game.Phase != MatchPhase.Result)
            {
                if (game.CanUseSkill) skills++;
                if (game.Phase == MatchPhase.Route) routes++;
                var action = game.ChooseAiAction();
                var reply = game.Act(game.ActiveSeat, game.Revision, action.Action, action.EdgeId, ++now);
                Check(reply.Accepted, "Classic balance sample rejected legal AI action");
                buys += reply.Events.Count(e => e.Kind == MatchEventKind.Purchased);
                rents += reply.Events.Count(e => e.Kind == MatchEventKind.RentPaid);
                upgrades += reply.Events.Count(e => e.Kind == MatchEventKind.Upgraded);
            }
            Console.WriteLine($"{seed},{buys},{rents},{upgrades},{game.Seats.Count(s=>s.Fame>0)},{skills},{routes}");
        }
    }
    private static void EconomyBoundaries()
    {
        Wallet debtor=new Wallet(20,0).PayRent(55);
        Check(debtor.Cash==0&&debtor.Debt==35,"bank advances only shortfall");
        debtor=debtor.Credit(25);Check(debtor.Cash==0&&debtor.Debt==10,"income repays debt first");
        debtor=debtor.Credit(16);Check(debtor.Cash==6&&debtor.Debt==0,"surplus becomes cash");
        Check(!new Wallet(0,1).CanSpend(0),"debt blocks voluntary spending even zero");
        Check(Economy.UpgradePrice(161,1)==81&&Economy.UpgradePrice(161,2)==121,"ceil upgrade prices");
        Check(Economy.Rent(55,3,true)==206,"regional bonus floors after multiply");
        Check(Economy.Rent(100,3,true)==250,"rent cap");
        Check(Economy.UpgradeValue(81)==60&&Economy.UpgradeValue(121)==90,"score flooring");
        Check(Economy.Score(new Wallet(0,25),160,60,2)==295,"score includes fame and debt");
        var owner=new Wallet(0,40).Credit(55);Check(owner.Cash==15&&owner.Debt==0,"rent receiver also repays debt");
        bool invalid=false;try{_ = new Wallet(-1,0);}catch(ArgumentOutOfRangeException){invalid=true;}
        Check(invalid,"negative wallets rejected");
    }
    private static LocalMatch New(int seed)
    {
        byte[] bytes=Enumerable.Range(0,32).Select(i=>(byte)(i+seed)).ToArray();
        return new LocalMatch(Board,Content,bytes,0);
    }
    private static void YoumuIdentity()
    {
        string[] ids={"reimu","marisa","sakuya","cirno","sanae","youmu","nitori","yukari"};
        foreach(string character in ids)
        {
            var g=new LocalMatch(Board,Content,Enumerable.Range(0,32).Select(i=>(byte)i).ToArray(),0,character);
            Check(g.Seats[g.HumanSeat].CharacterId==character,"selected character belongs to authority human");
            Check(g.Seats.Select(s=>s.CharacterId).Distinct().Count()==4,"no duplicate human/AI characters");
        }
        bool invalid=false;try{_ = new LocalMatch(Board,Content,new byte[32],0,"unknown");}catch(ArgumentException){invalid=true;}
        Check(invalid,"unknown character rejected");
    }
    private static (LocalMatch Game,long Now,int Seed) Defense(bool timeoutCompatible=false)
    {
        for(int seed=0;seed<1024;seed++)
        {
            var g=new LocalMatch(Board,Content,Enumerable.Range(0,32).Select(i=>(byte)(i+seed)).ToArray(),0,"youmu");long now=0;
            while(g.Phase!=MatchPhase.Result)
            {
                if(g.Phase==MatchPhase.RentDefense&&g.Round<=3&&(!timeoutCompatible||g.Inputs.Last().EdgeId==null||Board.Edges.Single(e=>e.Id==g.Inputs.Last().EdgeId).Kind==EdgeKind.Main))return(g,now,seed);
                var c=g.ChooseAiAction();Check(g.Act(g.ActiveSeat,g.Revision,c.Action,c.EdgeId,++now).Accepted,"legally reach rent defense");
            }
        }
        throw new Exception("No real defense opportunity found");
    }
    private static void YoumuDefense()
    {
        var setup=Defense();var g=setup.Game;long now=setup.Now;int actor=g.ActiveSeat,owner=g.LandingProperty!.OwnerSeat;
        int rent=g.PendingRent,reduced=rent-rent*40/100;long deadline=g.DeadlineMs;
        Check(g.Seats[actor].CharacterId=="youmu"&&g.CanUseSkill,"only ready youmu opens defense");
        Check(g.ChooseAiAction().Action==MatchAction.UseSkill,"AI chooses the same legal defense action");
        Check(g.DefendedRent==reduced&&g.PendingRent==g.RentAt(g.LandingProperty),"preview matches current capped rent baseline");
        string before=g.StateKey();
        Check(!g.Act((actor+1)%4,g.Revision,MatchAction.UseSkill,null,now+1).Accepted&&g.StateKey()==before,"wrong skill seat atomic rejection");
        Check(!g.Act(actor,g.Revision,MatchAction.UseSkill,"main",now+1).Accepted&&g.StateKey()==before,"skill rejects unrelated payload");
        var wallet=g.Seats[actor].Wallet;var receiver=g.Seats[owner].Wallet;int power=g.Seats[actor].Power;long revision=g.Revision;
        var reply=g.Act(actor,revision,MatchAction.UseSkill,null,++now);
        Check(reply.Accepted&&reply.Events.Count(e=>e.Kind==MatchEventKind.SkillUsed)==1,"skill emits authoritative event");
        Check(reply.Events.Single(e=>e.Kind==MatchEventKind.RentPaid).Amount==reduced,"reduced rent paid once");
        Check(g.Seats[actor].Power==power-2,"skill spends exactly two power");
        Check(g.Seats[actor].Wallet.Cash==wallet.PayRent(reduced).Cash&&g.Seats[actor].Wallet.Debt==wallet.PayRent(reduced).Debt,"rent debtor path unchanged");
        int income=reply.Events.Where(e=>e.Kind==MatchEventKind.TurnStarted&&e.Seat==owner).Sum(e=>e.Amount);
        Check(g.Seats[owner].Wallet.Cash==receiver.Credit(reduced+income).Cash&&g.Seats[owner].Wallet.Debt==receiver.Credit(reduced+income).Debt,"receiver debt repayment and next-turn income unchanged");
        Check(g.Seats[actor].SkillCooldownTurns==2,"current use waits until second next personal turn");
        before=g.StateKey();Check(!g.Act(actor,revision,MatchAction.UseSkill,null,++now).Accepted&&g.StateKey()==before,"stale skill cannot charge twice");
        int seen=0;
        while(g.Phase!=MatchPhase.Result&&seen<2)
        {
            if(g.ActiveSeat==actor&&g.Phase==MatchPhase.Roll){seen++;Check(g.Seats[actor].SkillCooldownTurns==2-seen,"CD1 skips exactly next personal turn");Check(!g.CanUseSkill,"skill unavailable outside payment window");}
            var c=g.ChooseAiAction();Check(g.Act(g.ActiveSeat,g.Revision,c.Action,c.EdgeId,++now).Accepted,"continue after skill");
        }
        Check(seen==2,"cooldown coverage reaches both following personal turns");
        var replay=new LocalMatch(Board,Content,Enumerable.Range(0,32).Select(i=>(byte)(i+setup.Seed)).ToArray(),0,"youmu");
        foreach(var input in g.Inputs)Check((input.Timeout?replay.Tick(input.NowMs):replay.Act(input.Seat,input.Revision,input.Action,input.EdgeId,input.NowMs)).Accepted,"skill replay accepts inputs");
        Check(replay.StateKey()==g.StateKey(),"skill character cooldown and payment replay equal");
        var fresh=new LocalMatch(Board,Content,Enumerable.Range(0,32).Select(i=>(byte)(i+setup.Seed)).ToArray(),0,"youmu");
        Check(fresh.Seats.All(s=>s.SkillCooldownTurns==0)&&fresh.Seats[fresh.HumanSeat].CharacterId=="youmu","restart retains selected character and resets skill cooldown");
        setup=Defense();g=setup.Game;actor=g.ActiveSeat;power=g.Seats[actor].Power;rent=g.PendingRent;deadline=g.DeadlineMs;
        Check(g.Tick(deadline-2000).Events.Single(e=>e.Kind==MatchEventKind.RentPaid).Amount==rent,"defense timeout pays full mandatory rent");
        Check(g.Seats[actor].Power==power&&g.Seats[actor].SkillCooldownTurns==0,"timeout neither spends power nor sets cooldown");
        // Isolated boundary fixture: resources below two cannot arise yet with one skill and regeneration.
        setup=Defense();g=setup.Game;actor=g.ActiveSeat;
        var powers=(int[])typeof(LocalMatch).GetField("powers",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(g)!;powers[actor]=1;
        before=g.StateKey();Check(!g.CanUseSkill&&!g.Act(actor,g.Revision,MatchAction.UseSkill,null,setup.Now+1).Accepted&&g.StateKey()==before,"insufficient power rejects without mutation");
        Check(g.ChooseAiAction().Action==MatchAction.Pass,"AI skips skill when resources unavailable");
        Check(g.Act(actor,g.Revision,MatchAction.Pass,null,setup.Now+1).Events.Single(e=>e.Kind==MatchEventKind.RentPaid).Amount==g.RentAt(g.Properties.Single(p=>p.Definition.Node==setup.Game.Seats[actor].Node)),"pass still pays full rent");
        // Isolated integer/loan boundaries use the real settlement path, not a second rules implementation.
        setup=Defense();g=setup.Game;actor=g.ActiveSeat;owner=g.LandingProperty!.OwnerSeat;
        var pending=typeof(LocalMatch).GetField("pendingRent",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        pending.SetValue(g,55);Check(g.DefendedRent==33,"55 rent reduces by exactly 22");
        pending.SetValue(g,56);Check(g.DefendedRent==34,"56 rent reduction floors 22.4 to 22");
        pending.SetValue(g,1);Check(g.DefendedRent==1,"one coin rent never rounds down payment");
        pending.SetValue(g,55);
        var wallets=(Wallet[])typeof(LocalMatch).GetField("wallets",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(g)!;
        wallets[actor]=new Wallet(10,0);wallets[owner]=new Wallet(0,500);
        reply=g.Act(actor,g.Revision,MatchAction.UseSkill,null,setup.Now+1);
        income=reply.Events.Where(e=>e.Kind==MatchEventKind.TurnStarted&&e.Seat==owner).Sum(e=>e.Amount);
        Check(g.Seats[actor].Wallet.Cash==0&&g.Seats[actor].Wallet.Debt==23,"defense bank advances only reduced-rent shortfall");
        Check(g.Seats[owner].Wallet.Cash==0&&g.Seats[owner].Wallet.Debt==500-33-income,"reduced rent repays receiver debt");
        setup=Defense(timeoutCompatible:true);g=setup.Game;
        var beforeLanding=new LocalMatch(Board,Content,Enumerable.Range(0,32).Select(i=>(byte)(i+setup.Seed)).ToArray(),0,"youmu");
        foreach(var input in g.Inputs.Take(g.Inputs.Count-1))Check(beforeLanding.Act(input.Seat,input.Revision,input.Action,input.EdgeId,input.NowMs).Accepted,"replay pre-defense landing");
        Check(beforeLanding.DeadlineMs==g.DeadlineMs,"rent defense never renews the turn budget");
        int turns=beforeLanding.CompletedTurns;power=beforeLanding.Seats[beforeLanding.ActiveSeat].Power;
        reply=beforeLanding.Tick(beforeLanding.DeadlineMs-2000);
        Check(reply.Accepted&&reply.Events.Single(e=>e.Kind==MatchEventKind.RentPaid).Amount==g.PendingRent,"timeout landing immediately settles full rent");
        Check(beforeLanding.CompletedTurns==turns+1&&beforeLanding.Phase!=MatchPhase.RentDefense&&!reply.Events.Any(e=>e.Kind==MatchEventKind.SkillUsed),"timeout landing cannot reopen an expired defense window");
    }
    private static void FullMatchesAndReplay()
    {
        int buys=0,rents=0,upgrades=0,routes=0;
        for(int seed=0;seed<1024;seed++)
        {
            LocalMatch game=New(seed);long now=0;int decisions=0;
            Check(game.Seats.Count==4&&game.Seats.Count(s=>s.Id=="human")==1,"four shuffled seats one human");
            while(game.Phase!=MatchPhase.Result)
            {
                Check(++decisions<160,"bounded game");
                MatchChoice choice=game.ChooseAiAction();
                if(choice.Action==MatchAction.Route)routes++;
                MatchReply reply=game.Act(game.ActiveSeat,game.Revision,choice.Action,choice.EdgeId,++now);
                Check(reply.Accepted,"policy legal");
                buys+=reply.Events.Count(e=>e.Kind==MatchEventKind.Purchased);
                rents+=reply.Events.Count(e=>e.Kind==MatchEventKind.RentPaid);
                int raised=reply.Events.Count(e=>e.Kind==MatchEventKind.Upgraded);
                if(raised>0&&upgrades<3)Console.WriteLine($"upgrade coverage seed={seed}, turn={game.CompletedTurns}");
                upgrades+=raised;
                Check(game.Seats.All(s=>s.Wallet.Cash>=0&&s.Wallet.Debt>=0&&s.Power<=5),"invariants");
            }
            Check(game.CompletedTurns==20&&game.Round==5,"five complete four-seat rounds");
            Check(game.Rankings().Count==4,"all seats remain ranked");
            LocalMatch replay=New(seed);
            foreach(MatchInput input in game.Inputs)
                Check((input.Timeout?replay.Tick(input.NowMs):replay.Act(input.Seat,input.Revision,input.Action,input.EdgeId,input.NowMs)).Accepted,"replay accepted");
            Check(game.StateKey()==replay.StateKey(),"replay same final state");
            LocalMatch fresh=New(seed);Check(fresh.Properties.All(p=>p.OwnerSeat<0)&&fresh.CompletedTurns==0,"restart owns no old property");
            Check(fresh.Seats.Sum(s=>s.Wallet.Cash)==4100,"only first turn income on restart");
        }
        Console.WriteLine($"transactions: buys={buys}, rents={rents}, upgrades={upgrades}, routes={routes}");
        Check(buys>100&&rents>50&&upgrades>10&&routes>100,"simulation exercises real economy and routes");
    }
    private static void TimeoutAndRejection()
    {
        LocalMatch game=New(9);string before=game.StateKey();
        Check(!game.Act((game.ActiveSeat+1)%4,0,MatchAction.Roll,null,1).Accepted,"wrong seat rejected");
        Check(!game.Act(game.ActiveSeat,3,MatchAction.Roll,null,1).Accepted,"stale revision rejected");
        Check(!game.Act(game.ActiveSeat,0,MatchAction.Purchase,null,1).Accepted,"wrong phase rejected");
        Check(!game.Tick(27999).Accepted,"timeout before cutoff rejected");
        Check(game.StateKey()==before,"rejected actions never mutate");
        Check(game.Tick(28000).Accepted&&game.CompletedTurns==1,"timeout completes main route and skips transactions");
        Check(game.Properties.All(p=>p.OwnerSeat<0),"timeout never buys");
        Check(!game.Act(game.ActiveSeat,game.Revision,MatchAction.Roll,null,27999).Accepted,"time monotonic");
        long now=28000;
        while(game.Phase!=MatchPhase.Result){now+=28000;Check(game.Tick(now).Accepted,"successive timeout advances");}
        Check(game.CompletedTurns==20,"timeout game finishes");
        Check(!game.Tick(now+30000).Accepted,"finished game immutable");
        // Find a genuine purchase through legal movement; a stale double-click must not charge twice.
        game=New(0);now=0;
        while(game.Phase!=MatchPhase.Purchase){var c=game.ChooseAiAction();Check(game.Act(game.ActiveSeat,game.Revision,c.Action,c.EdgeId,++now).Accepted,"reach offer");}
        int actor=game.ActiveSeat;long rev=game.Revision;
        Check(game.Act(actor,rev,MatchAction.Purchase,null,++now).Accepted,"purchase accepted");
        before=game.StateKey();Check(!game.Act(actor,rev,MatchAction.Purchase,null,++now).Accepted&&game.StateKey()==before,"double purchase rejected atomically");
    }
    private static void Ranking()
    {
        var results=Economy.Rank(new[]{new ScoreEntry(0,100,1,50),new ScoreEntry(1,100,1,50),new ScoreEntry(2,100,0,100),new ScoreEntry(3,80,5,80)});
        Check(results[0].Rank==1&&results[1].Rank==1&&results[2].Rank==3&&results[3].Rank==4,"competition ranking with exact ties");
        Check(results[0].Seat==0&&results[1].Seat==1,"stable display order within tie");
    }
    private static PropertyDefinition[] ReadContent()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"economy-v06.json")));
        return doc.RootElement.GetProperty("properties").EnumerateArray().Select(p=>new PropertyDefinition(p.GetProperty("node").GetString()!,p.GetProperty("region").GetString()!,p.GetProperty("name").GetString()!,p.GetProperty("price").GetInt32(),p.GetProperty("rent").GetInt32())).ToArray();
    }
    private static BoardGraph ReadBoard()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"board-v1.json")));
        return new BoardGraph(doc.RootElement.GetProperty("nodes").EnumerateArray().Select(n=>n.GetString()!),doc.RootElement.GetProperty("edges").EnumerateArray().Select(e=>new BoardEdge(e.GetProperty("id").GetString()!,e.GetProperty("from").GetString()!,e.GetProperty("to").GetString()!,e.GetProperty("kind").GetString()=="main"?EdgeKind.Main:EdgeKind.Shortcut)));
    }
}
