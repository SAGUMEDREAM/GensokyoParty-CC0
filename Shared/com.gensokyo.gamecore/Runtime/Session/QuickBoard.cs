// SPDX-License-Identifier: CC0-1.0
using System.Linq;
using System.Collections.Generic;
using GP.Domain;

namespace GP.Session
{
    public sealed class QuickNode
    {
        public readonly string Id, Name, Region, Kind;
        public readonly int X, Z, Price, BaseRent;
        public int Next { get; internal set; }
        public int Shortcut { get; internal set; } = -1;
        internal QuickNode(string id,int x,int z,string name,string region,string kind,int price=0,int rent=0)
        { Id=id; X=x; Z=z; Name=name; Region=region; Kind=kind; Price=price; BaseRent=rent; }
    }

    public static class QuickBoard
    {
        public const string MapId="tho-quick36-v1";
        public static readonly QuickNode[] Nodes={
            new QuickNode("00",0,0,"博丽神社","hakurei-shrine","start"),
            new QuickNode("01",8,0,"商业街","human-village","property",160,30),
            new QuickNode("N01",16,0,"水车小铺","human-village","property",140,25),
            new QuickNode("02",24,0,"寺子屋","human-village","property",120,20),
            new QuickNode("N02",32,0,"村落见闻","human-village","event"),
            new QuickNode("03",40,0,"林间歇脚处","magic-forest","event"),
            new QuickNode("04",40,-8,"雾雨魔法店","magic-forest","property",180,35),
            new QuickNode("05",48,-8,"香霖堂","magic-forest","property",160,30),
            new QuickNode("06",48,0,"灵力泉","misty-lake","power"),
            new QuickNode("N06",56,0,"雾湖调查","misty-lake","fame"),
            new QuickNode("07",64,0,"红魔馆庭院","scarlet-mansion","property",220,40),
            new QuickNode("N07",64,8,"馆前商亭","scarlet-mansion","property",180,35),
            new QuickNode("08",64,16,"大图书馆","scarlet-mansion","property",260,50),
            new QuickNode("N08",64,24,"图书卡台","scarlet-mansion","draw"),
            new QuickNode("09",64,32,"山脚驿站","youkai-mountain","event"),
            new QuickNode("10",72,32,"河童工坊","youkai-mountain","property",200,40),
            new QuickNode("11",72,40,"守矢参道","youkai-mountain","property",240,45),
            new QuickNode("12",64,40,"能力卡市场","youkai-mountain","draw"),
            new QuickNode("N12",64,48,"山间见闻","youkai-mountain","event"),
            new QuickNode("13",64,56,"竹林小径","bamboo-forest","property",140,25),
            new QuickNode("N13",56,56,"竹林清泉","bamboo-forest","power"),
            new QuickNode("14",48,56,"永远亭药房","bamboo-forest","property",220,40),
            new QuickNode("N14",40,56,"竹艺铺","bamboo-forest","property",160,30),
            new QuickNode("15",32,56,"地底入口","old-hell","event"),
            new QuickNode("16",32,64,"旧都集市","old-hell","property",200,40),
            new QuickNode("17",24,64,"地灵殿前庭","old-hell","property",280,55),
            new QuickNode("18",24,56,"异变调查点","old-hell","fame"),
            new QuickNode("N18",16,56,"地底调查","netherworld","fame"),
            new QuickNode("19",8,56,"冥界入口","netherworld","property",240,45),
            new QuickNode("N19",0,56,"冥界见闻","netherworld","event"),
            new QuickNode("20",0,48,"白玉楼庭院","netherworld","property",320,60),
            new QuickNode("N20",0,40,"花间见闻","netherworld","event"),
            new QuickNode("21",0,32,"寺院市集","myouren-temple","property",160,30),
            new QuickNode("N21",0,24,"寺前茶摊","myouren-temple","property",140,25),
            new QuickNode("22",0,16,"寺院参道","myouren-temple","property",180,35),
            new QuickNode("23",0,8,"神社茶歇","hakurei-shrine","event"),
        };
        public static readonly BoardGraph Graph;
        public static string EdgeId(int from,int to)=>"e"+Nodes[from].Id+"_"+Nodes[to].Id;
        static QuickBoard()
        {
            var edges=new List<BoardEdge>();
            for(int i=0;i<Nodes.Length;i++)
            {
                int next=(i+1)%Nodes.Length;
                Nodes[i].Next=next;
                edges.Add(new BoardEdge(EdgeId(i,next),Nodes[i].Id,Nodes[next].Id,EdgeKind.Main));
            }
            foreach(var pair in new[]{("03","06"),("09","12"),("15","18")})
            {
                int a=System.Array.FindIndex(Nodes,n=>n.Id==pair.Item1);
                int b=System.Array.FindIndex(Nodes,n=>n.Id==pair.Item2);
                Nodes[a].Shortcut=b;
                edges.Add(new BoardEdge(EdgeId(a,b),pair.Item1,pair.Item2,EdgeKind.Shortcut));
            }
            Graph=new BoardGraph(Nodes.Select(n=>n.Id),edges);
        }
    }
}
