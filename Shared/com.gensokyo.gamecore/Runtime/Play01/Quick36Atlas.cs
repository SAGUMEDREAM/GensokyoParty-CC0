// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Session;
using UnityEngine;

namespace GensokyoParty.Quick36
{
    public sealed partial class Quick36Game
    {
        const string AtlasStorage = "grand-tour-discoveries-v1";
        static readonly string[] Categories={"作品","地点","角色","事件","异变"};
        static readonly string[] WorldNames={"大巡游地表","旧地狱","冥界"};
        static readonly string[] EventTitles={"神社赛钱箱","西行妖盛开","文文新闻","永远亭义诊","河童发明","幽幽子食欲"};
        static readonly string[] EventNotes={"可奉纳赛钱换取名望。","观樱见闻增加名望。","阅读报道后抽取符卡。","接受诊治以恢复灵力。","试验可能获得现金，也可能造成损失。","宴席支出可能触发灵梦的梦想封印。"};
        readonly HashSet<string> atlasKeys=new HashSet<string>(StringComparer.Ordinal);
        bool atlasOpen,atlasLoaded;
        int atlasCategory,atlasPage,atlasSelected,mapWorld;
        string travelCaption="";
        float travelCaptionUntil;
        static int WorldIndex(int node) => node>=GrandTourBoard.Netherworld?2:node>=GrandTourBoard.Underground?1:0;

        void LoadAtlas()
        {
            if(atlasLoaded)return;
            atlasLoaded=true;
            if(!AtlasProof)foreach(var key in PlayerPrefs.GetString(AtlasStorage,"").Split('\n'))
                if(key.Length>0)atlasKeys.Add(key);
        }
        readonly bool AtlasProof=Environment.GetCommandLineArgs().Contains("-gp-tour-proof");
        void RecordAtlas()
        {
            LoadAtlas();
            int before=atlasKeys.Count;
            foreach(int node in Match.DiscoveredNodes)atlasKeys.Add("place:"+Match.Board[node].Id);
            foreach(string key in Match.DiscoveredInteractions)atlasKeys.Add(key);
            if(atlasKeys.Count!=before && !AtlasProof){
                PlayerPrefs.SetString(AtlasStorage,string.Join("\n",atlasKeys.OrderBy(key=>key,StringComparer.Ordinal)));
                PlayerPrefs.Save();
            }
        }
        void OpenAtlas()
        {
            LoadAtlas();atlasCategory=atlasPage=atlasSelected=0;atlasOpen=true;Render();
        }
        void PreviewWorld(int index)
        {
            mapWorld=index;inspectedRegion=-1;
            if(index==0)world.InspectRegion(new Vector3(3,2,4),65);
            else {
                int begin=index==1?GrandTourBoard.Underground:GrandTourBoard.Netherworld;
                var a=BoardNodes[begin];var b=BoardNodes[begin+6];
                world.InspectRegion(new Vector3((a.X+b.X)*.5f,1,(a.Z+b.Z)*.5f),index==2?30:26);
            }
            Render();
        }
        void WorldIndexButtons()
        {
            for(int i=0;i<WorldNames.Length;i++){
                int index=i;
                Button(sheet,WorldNames[i],1020+185*i,18,180,54,()=>PreviewWorld(index),i==mapWorld,21);
            }
            if(mapWorld==0)return;
            int begin=mapWorld==1?GrandTourBoard.Underground:GrandTourBoard.Netherworld;
            int[] stops=mapWorld==1?new[]{1,2,4,6}:new[]{0,3,4,6};
            for(int i=0;i<stops.Length;i++){
                var node=BoardNodes[begin+stops[i]];
                var point=new Vector3(node.X,1,node.Z);
                if(node.Id=="N06")point+=new Vector3(2,4,5);
                if(node.Id=="U06")point+=new Vector3(-4,1,-5);
                Button(sheet,node.Name,1343,101+i*59,230,51,
                    ()=>world.InspectRegion(point,10),false,19);
            }
            var card=Paper(sheet,"Ivory",20,91,374,97).transform;
            Text(card,mapWorld==1?"B53 地下洞口":"B83 冥界入口",15,7,342,40,24,Ink,true);
            Text(card,mapWorld==1?"经妖怪之山支路进入 · 地热经营":"经寺院河畔支路进入 · 春度经营",15,47,342,37,18,Plum);
        }

        sealed class AtlasEntry
        {
            public readonly string Title,Detail,Hint;
            public readonly bool Open;
            public readonly int Portrait;
            public AtlasEntry(string title,string detail,string hint,bool open,int portrait=-1){
                Title=title;Detail=detail;Hint=hint;Open=open;Portrait=portrait;
            }
        }
        IEnumerable<AtlasEntry> Entries(int tab)
        {
            var board=GrandTourBoard.Nodes;
            if(tab==0){
                foreach(var item in WorkEntries){
                    string id=item[1];
                    var place=board.First(n=>n.Id==id);
                    yield return new AtlasEntry(item[0],item[2]+"\n\n巡游地点   "+place.Region+" · "+place.Name,
                        "探索 "+place.Id+" "+place.Name,atlasKeys.Contains("place:"+id));
                }
            }else if(tab==1){
                foreach(var n in board){
                    string detail=n.Region+"   /   "+n.Id+"\n\n"+Kind(n.Kind);
                    if(n.Price>0)detail+="\n取得经营权 "+n.Price+" 币    基础租金 "+n.BaseRent+" 币";
                    string commission=QuickMatch.CommissionTitle(n.Id);
                    if(commission.Length>0)detail+="\n地点委托   "+commission;
                    if(n.Id=="B53"||n.Id=="B83")detail+="\n可从此地前往"+(n.Id=="B53"?"旧地狱":"冥界");
                    yield return new AtlasEntry(n.Name,detail,"探索 "+n.Region+" · "+n.Id,atlasKeys.Contains("place:"+n.Id));
                }
            }else if(tab==2){
                for(int i=0;i<Heroes.Length;i++)yield return new AtlasEntry(Names[i],
                    "巡游能力   "+Skills[i]+"\n\n"+Ability[i]+"。","让"+Names[i]+"在巡游中行动",atlasKeys.Contains("hero:"+Heroes[i]),i);
            }else if(tab==3){
                for(int i=0;i<EventTitles.Length;i++)yield return new AtlasEntry(EventTitles[i],EventNotes[i],
                    "在事件格触发此见闻",atlasKeys.Contains("event:"+EventTitles[i]));
                foreach(var n in board){
                    string title=QuickMatch.CommissionTitle(n.Id);
                    if(title.Length>0)yield return new AtlasEntry(title,"委托地点   "+n.Region+" · "+n.Name+"\n\n"+CommissionNotes(n.Id),
                        "在 "+n.Id+" "+n.Name+" 办理委托",atlasKeys.Contains(n.Id));
                }
            }else{
                var names=new[]{"红雾","春雪","永夜"};
                var notes=new[]{"红魔馆租金暂时增加。两次调查可为贡献者带来现金奖励。","春雪期间在调查点获取额外名望，合作调查可提前解决异变。","永夜期间补给可以额外恢复灵力，调查可推动异变解决。"};
                for(int i=0;i<names.Length;i++)yield return new AtlasEntry(names[i]+"异变",notes[i],"经历"+names[i]+"异变",atlasKeys.Contains("incident:"+names[i]));
            }
        }
        static string CommissionNotes(string id)
        {
            switch(id){
                case "B12":return "奉纳 30 币，换取 1 名望。";
                case "M04":return "添办宴席需 30 币，可获得 1 名望。";
                case "M07":return "回答寺子屋的经营问题，答对获得 1 名望。";
                case "M08":return "整理书架可获一张符卡；登记藏书可获 30 币。";
                case "M10":return "享用宴席需 30 币，可恢复 1 灵力。";
                case "M11":return "为村民运送货物，获得 30 币。";
                case "M12":return "交出一张手牌，以鉴定所得的符卡换入手中。";
                case "M14":return "从店内可用的符卡中选择一张领取。";
                case "B33":return "交付采集的食用菌，获得 30 币。";
                case "B42":return "整理魔导书可用 1 灵力换 1 名望；修复书架可用 1 灵力换 40 币。";
                case "M25":return "采访瀑布巡守，获得 1 名望。";
                case "M26":return "试作工具可使下次扩建少付 20 币。";
                case "B51":return "花费 35 币从市集提供的符卡中选择一张。";
                case "B62":return "完成遗迹拓印，获得 1 名望。";
                case "B72":return "接受义诊，恢复 1 灵力。";
                case "M42":return "拾回宝船残片，获得 30 币。";
                case "M46":return "记录太阳花花期，获得 1 名望。";
                case "B82":return "打捞河畔的沉箱，获得 30 币。";
                case "U01":case "U02":return "交付 1 份地热可获 70 币。地热耗尽时可用 1 灵力添薪蓄热。";
                case "U04":return "交付 1 份地热可获 70 币与 1 名望。地热耗尽时可用 1 灵力添薪。";
                case "U06":case "U08":return "巡检炉心，蓄存 1 份地热。每席最多持有 3 份。";
                case "U10":return "交付地热矿样，获得 30 币。";
                case "N03":case "N10":return "拾取散落的春度，每席最多携带 3 份。";
                case "N06":case "N11":return "归还 1 份春度可获 2 名望。没有春度时可在此采集碎片。";
                default:return "";
            }
        }
        static string Kind(string kind)
        {
            switch(kind){
                case "property":return "经营地产";
                case "event":return "幻想乡见闻";
                case "gate":return "边界与往来";
                case "draw":return "符卡补给";
                case "power":return "灵力补给";
                case "fame":return "地方调查";
                case "commission":return "地方委托";
                default:return "巡游起点";
            }
        }
        static readonly string[][] WorkEntries={
            new[]{"TH06   东方红魔乡","M19","红雾与红魔馆。巡游可在馆前经营，在图书支路承接整理委托。"},
            new[]{"TH07   东方妖妖梦","N06","春雪、冥界与西行妖。巡游在冥界开设独立线路，可于庭院经营春度。"},
            new[]{"TH7.5   东方萃梦想","M04","宴会题材。神社宴席在棋盘中改编为巡游委托。"},
            new[]{"TH08   东方永夜抄","M37","永夜与永远亭。竹林内的商铺、药材补给和义诊共同组成巡游路线。"},
            new[]{"TH09   东方花映塚","M46","花田题材。巡游可在太阳花田记录花期。"},
            new[]{"TH9.5   东方文花帖","M25","摄影报道题材。巡游在九天瀑布设置采访委托。"},
            new[]{"TH10   东方风神录","M27","妖怪之山与守矢神社。巡游将山地商亭、工坊与采访点连成一线。"},
            new[]{"TH11   东方地灵殿","U04","地灵殿与旧地狱。巡游可从地下洞口进入，在旧都、温泉与工坊经营。"},
            new[]{"TH12   东方星莲船","M42","命莲寺。巡游在寺院参道设置经营权与本地委托。"},
            new[]{"TH14   东方辉针城","M43","柳之运河。巡游将运河旁的商亭设为可经营地产。"},
            new[]{"TH15   东方绀珠传","B73","月面旅行题材。竹林支路的月面入口提供地表互动。"},
            new[]{"TH16   东方天空璋","B63","后户题材。圣域支路的后户入口提供地表互动。"},
            new[]{"TH18   东方虹龙洞","B51","能力卡交易题材。巡游在支路卡市以现金换取可用符卡。"},
            new[]{"TH20   东方锦上京","M34","山麓圣域与异变石题材。巡游将调查点和遗迹拓印连入山麓路线。"},
            new[]{"出版物   东方铃奈庵","M08","铃奈庵。巡游可整理书架并领取报酬。"},
            new[]{"出版物   东方香霖堂","M12","香霖堂。巡游中的古物鉴定可以交换手牌。"},
            new[]{"出版物   东方醉蝶华","M10","鲵吞亭。巡游在店内设置可恢复灵力的宴席。"}
        };
        void Atlas()
        {
            var book=Paper(sheet,"Ivory",113,67,1374,766).transform;
            Text(book,"幻想乡图鉴",48,22,440,76,49,Ink,true);
            if(Match!=null && !Finished){
                Text(book,"回合计时继续",722,34,193,58,20,Plum,false,true);
                timer=Text(book,"",923,34,160,58,23,Plum,true,true);
            }
            Button(book,"合上图鉴",1110,34,223,58,()=>{atlasOpen=false;Render();},false,22);
            for(int i=0;i<Categories.Length;i++){
                int tab=i;
                Button(book,Categories[i],45+i*257,116,242,57,()=>{atlasCategory=tab;atlasPage=atlasSelected=0;Render();},i==atlasCategory,24);
            }
            var entries=Entries(atlasCategory).OrderByDescending(item=>item.Open).ToArray();
            const int pageSize=6;
            int pages=(entries.Length+pageSize-1)/pageSize;
            atlasSelected=Mathf.Clamp(atlasSelected,atlasPage*pageSize,Math.Min(entries.Length-1,(atlasPage+1)*pageSize-1));
            Text(book,"已收录   "+entries.Count(item=>item.Open)+" / "+entries.Length,50,181,460,46,22,Plum,true);
            for(int i=atlasPage*pageSize;i<Math.Min(entries.Length,(atlasPage+1)*pageSize);i++){
                int index=i;var item=entries[i];
                Button(book,(item.Open?"":"待发现  ·  ")+item.Title,46,237+(i%pageSize)*63,518,56,()=>{atlasSelected=index;Render();},i==atlasSelected,21);
            }
            var selected=entries[atlasSelected];
            var leaf=Paper(book,"Indigo",597,208,732,449).transform;
            if(selected.Portrait>=0 && selected.Open)Pic(leaf,Art.Portraits[ArtIds[selected.Portrait]],505,20,180,164);
            Text(leaf,selected.Open?"巡游手记":"探索线索",28,25,445,40,23,Gold,true);
            Text(leaf,selected.Title,28,82,selected.Portrait>=0?475:674,81,37,Cream,true);
            Text(leaf,selected.Open?selected.Detail:selected.Hint,31,181,664,187,26,Cream);
            if(selected.Open)Text(leaf,selected.Hint,32,373,660,50,20,Gold);
            if(atlasPage>0)Button(book,"上一页",47,655,141,54,()=>{atlasPage--;atlasSelected=atlasPage*pageSize;Render();},false,18);
            Text(book,(atlasPage+1)+" / "+pages,204,657,164,50,20,Ink,false,true);
            if(atlasPage+1<pages)Button(book,"下一页",417,655,147,54,()=>{atlasPage++;atlasSelected=atlasPage*pageSize;Render();},false,18);
            Text(book,"原作题材 · 巡游经营、委托与旅行规则为本作改编",602,665,720,45,18,Plum);
        }
    }
}
