// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.Reflection;
using GP.Domain;
using GP.Session;

// stage36-v2.8: demands spare last place and can be answered, spare cards are worth holding, deliveries differ.
static class StageCardChecks
{
    static readonly string[] Heroes={"reimu","sakuya","youmu","yukari"};
    const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static void Check(bool ok,string text){if(!ok)throw new Exception("Stage cards: "+text);}
    static void Set(object target,string name,object value)
    {
        var property=target.GetType().GetProperty(name,Any);
        if(property!=null)property.SetValue(target,value);else target.GetType().GetField(name,Any)!.SetValue(target,value);
    }
    static int At(QuickMatch game,string id)=>Array.FindIndex(game.Board,n=>n.Id==id);
    // Seat 0 to act with an empty hand; cash decides the standings.
    static QuickMatch Stage(params int[] cash)
    {
        var game=new QuickMatch(21,Heroes,0,12,true,false,true);
        for(int i=0;i<4;i++){Set(game.Seats[i],"Wallet",new Wallet(cash.Length>i?cash[i]:500,0));game.Seats[i].Hand.Clear();}
        return game;
    }
    static string[] Demands(QuickMatch game)=>game.Options.Where(o=>o.Id.StartsWith("demand:")).Select(o=>o.Id).ToArray();
    static bool Offers(QuickMatch game,string id)=>game.Options.Any(o=>o.Id==id);

    static void Demand()
    {
        var game=Stage(500,300,400,600);game.Seats[0].Hand.Add(QuickMatch.Demand);
        Check(Demands(game).SequenceEqual(new[]{"demand:2","demand:3"}),"last place is off limits");
        Check(game.AiChoice()=="demand:3","computer seats go for the leader");
        var duel=Stage(500,300);duel.Seats[0].Hand.Add(QuickMatch.Demand);
        foreach(int gone in new[]{2,3})((int[])typeof(QuickMatch).GetField("eliminatedOn",Any)!.GetValue(duel)!)[gone]=0;
        Check(Demands(duel).SequenceEqual(new[]{"demand:1"}),"a duel has no protected seat");

        foreach(var (hero,barrier,power,answer,cost,left) in new[]{
            ("sakuya",false,2,"spirit",30,0),("sakuya",true,2,"barrier",30,2),("reimu",false,2,"reimu",0,0),("sakuya",false,1,"pay",60,1)}){
            game=Stage(500,500,400,500);game.Seats[0].Hand.Add(QuickMatch.Demand);
            Set(game.Seats[1],"Character",hero);Set(game.Seats[1],"Power",power);if(barrier)game.Seats[1].Hand.Add(QuickMatch.Barrier);
            Check(game.Act("demand:1",10),"demand played");
            var quote=game.StageDecisionQuotes(1).Single(q=>q.action==answer);
            Check(Offers(game,"spirit")==(!barrier&&power>=2)&&Offers(game,"reimu")==(hero=="reimu"),"answers match hand, power and hero");
            Check(game.Act(answer,20)&&game.Seats[1].Cash==500-cost&&game.Seats[0].Cash==500+cost&&game.Seats[1].Power==left,answer+" settles "+cost);
            Check(quote.bill.after==game.Seats[1].Cash&&quote.power==power-left,answer+" quote matches");
        }
        Check(game.Phase=="roll","play returns to the attacker");
        game=Stage(500,500,400,500);game.Seats[0].Hand.Add(QuickMatch.Demand);Set(game.Seats[1],"Character","reimu");Set(game.Seats[1],"Power",5);Set(game.Seats[1],"ReadyRound",3);
        Check(game.Act("demand:1",10)&&!Offers(game,"reimu")&&Offers(game,"spirit"),"a cooling skill leaves the plain defence");
    }
    static void Cards()
    {
        var game=Stage();int shop=At(game,"20");game.Seats[0].Hand.Add(QuickMatch.License);
        Set(game.Seats[0],"Node",shop);Set(game,"Phase","buy");int score=game.Score(0);
        Check(game.Act("license",10)&&game.Seats[0].Cash==500-224&&game.Score(0)==score+96,"the discount is kept as profit");

        game=Stage();shop=At(game,"08");Set(game.Seats[0],"Power",3);game.Seats[0].Hand.Add(QuickMatch.Spark);
        game.Owners[shop]=1;game.Levels[shop]=2;
        ((int[])typeof(QuickMatch).GetField("upgradePaid",Any)!.GetValue(game)!)[shop]=Economy.UpgradePrice(game.Board[shop].Price,1);
        int before=game.Score(1);
        Check(game.Act("spark:"+shop,10)&&game.Levels[shop]==1&&game.Rent(shop)==0,"spark closes the till and drops a level");
        Check(game.Score(1)==before,"what the owner spent stays an asset");
        game=Stage();Set(game.Seats[0],"Power",3);game.Seats[0].Hand.Add(QuickMatch.Spark);game.Owners[shop]=1;game.Levels[shop]=1;
        Check(game.Act("spark:"+shop,10)&&game.Levels[shop]==1&&game.Owners[shop]==1,"a first level shop is only frozen");
    }
    static void Skills()
    {
        var game=Stage();Set(game.Seats[0],"Character","yukari");Set(game.Seats[0],"Power",2);
        Check(game.Act("gap:3",10)&&game.Seats[0].Power==0&&game.Steps==3,"gap costs two");
        game=Stage();Set(game.Seats[0],"Power",1);Set(game,"Phase","event");Set(game,"pendingEvent","神社赛钱箱");
        Check(game.Act("donate",10)&&game.Seats[0].Power==3&&game.Seats[0].Fame==1&&game.Seats[0].Cash==450,"offering grants fame and power");
        game=Stage();Set(game.Seats[0],"Power",4);Set(game,"Phase","event");Set(game,"pendingEvent","神社赛钱箱");
        Check(game.Act("donate",10)&&game.Seats[0].Power==5,"power stops at five");
    }
    static void Errands()
    {
        var game=Stage();Set(game,"Turn",8);Set(game.Seats[0],"Node",At(game,"09"));
        Check(game.Act("job:1",10),"heat registered");
        Set(game,"Phase","route");Set(game,"Remaining",2);
        Check(game.RouteErrand(false).Length>0&&game.RouteErrand(true).Length==0,"only the main road reaches the pickup");
        Check(game.StageDecisionQuotes(0).Single(q=>q.action=="main").errand==game.RouteErrand(false),"phones see the same errand");
        Check(game.AiChoice()=="main","computer seats detour for an open delivery");
    }
    static void Expansion()
    {
        var game=Stage();int shop=At(game,"08");game.Owners[shop]=0;game.Levels[shop]=1;int cash=game.Seats[0].Cash,score=game.Score(0);
        Check(game.Act("invest:"+shop,10)&&game.Levels[shop]==2&&game.Seats[0].Cash<cash&&game.Score(0)==score,"expanding turns cash into the same amount of assets");
    }
    static void OtherModes()
    {
        var plain=new QuickMatch(21,Heroes,0,10);int own=At(plain,"08");plain.Owners[own]=0;plain.Levels[own]=1;Set(plain.Seats[0],"Node",own);Set(plain,"Phase","upgrade");
        int before=plain.Score(0),held=plain.Seats[0].Cash;Check(plain.Act("upgrade",10),"quick games expand");int spent=held-plain.Seats[0].Cash;
        Check(spent>0&&before-plain.Score(0)==spent-spent*3/4,"quick games still book three quarters of an expansion");
        var old=new QuickMatch(21,Heroes,0,10);old.Seats[0].Hand.Clear();old.Seats[0].Hand.Add(QuickMatch.Wind);
        Check(Offers(old,"wind"),"quick games keep the early +1");
        old.Seats[0].Hand.Clear();old.Seats[0].Hand.Add(QuickMatch.License);Set(old.Seats[0],"Node",At(old,"20"));Set(old,"Phase","buy");int cash=old.Seats[0].Cash;
        Check(old.Act("license",10)&&cash-old.Seats[0].Cash==288,"quick games keep the ten percent discount");
    }
    public static void Run(){Demand();Cards();Skills();Errands();Expansion();OtherModes();Console.WriteLine("Stage cards, skills, deliveries, offerings and expansion v2.8 checks PASS");}
}
