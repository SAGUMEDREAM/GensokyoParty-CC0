// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using System.Linq;
using GP.Domain;

namespace GP.Session
{
    public static class GrandTourBoard
    {
        public const string SurfaceId = "grand-tour-surface-v1", UndergroundId = "grand-tour-underground-v1";
        public const int Underground = 72, Gateway = 62, Netherworld = 84, NetherGateway = 71;
        public const string NetherworldId = "grand-tour-netherworld-v1";
        public static readonly QuickNode[] Nodes = {
            new QuickNode("M00", -48, -32, "神社起点", "博丽神社与结界", "start"),
            new QuickNode("M01", -40, -32, "神社参道", "博丽神社与结界", "property", 140, 28),
            new QuickNode("M02", -32, -32, "赛钱箱旁商亭", "博丽神社与结界", "property", 160, 32),
            new QuickNode("M03", -24, -32, "结界调查点", "博丽神社与结界", "fame"),
            new QuickNode("M04", -16, -32, "神社宴会", "博丽神社与结界", "event"),
            new QuickNode("M05", -16, -40, "符箓补给", "博丽神社与结界", "draw"),
            new QuickNode("M06", -8, -40, "人里商业街", "人间之里", "property", 240, 48),
            new QuickNode("M07", 0, -40, "寺子屋周边", "人间之里", "property", 260, 52),
            new QuickNode("M08", 8, -40, "铃奈庵", "人间之里", "property", 120, 24),
            new QuickNode("M09", 16, -40, "村落集市", "人间之里", "event"),
            new QuickNode("M10", 24, -40, "鲵吞亭", "人间之里", "property", 160, 32),
            new QuickNode("M11", 24, -32, "村民委托", "人间之里", "commission"),
            new QuickNode("M12", 24, -24, "香霖堂", "魔法森林", "property", 200, 40),
            new QuickNode("M13", 32, -24, "森林奇遇", "魔法森林", "event"),
            new QuickNode("M14", 40, -24, "雾雨魔法店", "魔法森林", "property", 240, 48),
            new QuickNode("M15", 48, -24, "魔法素材补给", "魔法森林", "draw"),
            new QuickNode("M16", 56, -24, "林间商亭", "魔法森林", "property", 120, 24),
            new QuickNode("M17", 56, -16, "森林调查点", "魔法森林", "fame"),
            new QuickNode("M18", 56, -8, "雾之湖岸", "雾之湖与红魔馆", "property", 160, 32),
            new QuickNode("M19", 56, 0, "红魔馆前庭", "雾之湖与红魔馆", "property", 180, 36),
            new QuickNode("M20", 56, 8, "馆前商亭", "雾之湖与红魔馆", "property", 200, 40),
            new QuickNode("M21", 56, 16, "红雾调查点", "雾之湖与红魔馆", "fame"),
            new QuickNode("M22", 48, 16, "图书馆相关补给", "雾之湖与红魔馆", "draw"),
            new QuickNode("M23", 40, 16, "妖精恶作剧", "雾之湖与红魔馆", "event"),
            new QuickNode("M24", 32, 16, "山脚商亭", "妖怪之山", "property", 120, 24),
            new QuickNode("M25", 32, 24, "九天瀑布调查", "妖怪之山", "fame"),
            new QuickNode("M26", 32, 32, "河童工坊", "妖怪之山", "property", 160, 32),
            new QuickNode("M27", 32, 40, "守矢神社周边", "妖怪之山", "property", 180, 36),
            new QuickNode("M28", 32, 48, "山地新闻", "妖怪之山", "event"),
            new QuickNode("M29", 24, 48, "山道符卡补给", "妖怪之山", "draw"),
            new QuickNode("M30", 16, 48, "山麓市集", "山麓与圣域", "property", 240, 48),
            new QuickNode("M31", 8, 48, "能力卡补给", "山麓与圣域", "draw"),
            new QuickNode("M32", 0, 48, "圣域外围商亭", "山麓与圣域", "property", 120, 24),
            new QuickNode("M33", -8, 48, "圣域调查点", "山麓与圣域", "fame"),
            new QuickNode("M34", -8, 40, "异变石传闻", "山麓与圣域", "event"),
            new QuickNode("M35", -8, 32, "山麓异象", "山麓与圣域", "fame"),
            new QuickNode("M36", -16, 32, "竹林小径", "迷途竹林与永远亭", "property", 200, 40),
            new QuickNode("M37", -24, 32, "永远亭前", "迷途竹林与永远亭", "property", 220, 44),
            new QuickNode("M38", -32, 32, "迷路事件", "迷途竹林与永远亭", "event"),
            new QuickNode("M39", -40, 32, "月光调查点", "迷途竹林与永远亭", "fame"),
            new QuickNode("M40", -48, 32, "竹林药屋", "迷途竹林与永远亭", "property", 120, 24),
            new QuickNode("M41", -48, 24, "药材补给", "迷途竹林与永远亭", "draw"),
            new QuickNode("M42", -48, 16, "命莲寺参道", "寺院、花田与河畔", "property", 160, 32),
            new QuickNode("M43", -48, 8, "柳之运河商亭", "寺院、花田与河畔", "property", 180, 36),
            new QuickNode("M44", -48, 0, "花田奇遇", "寺院、花田与河畔", "event"),
            new QuickNode("M45", -48, -8, "再思之道调查", "寺院、花田与河畔", "fame"),
            new QuickNode("M46", -48, -16, "太阳花田周边", "寺院、花田与河畔", "property", 240, 48),
            new QuickNode("M47", -48, -24, "祈福符卡点", "寺院、花田与河畔", "draw"),
            new QuickNode("B11", -48, -40, "石灯商亭", "博丽神社与结界", "property", 120, 24),
            new QuickNode("B12", -40, -40, "绘马委托", "博丽神社与结界", "commission"),
            new QuickNode("B13", -32, -40, "神社休憩处", "博丽神社与结界", "power"),
            new QuickNode("B21", -8, -48, "水车工坊", "人间之里", "property", 180, 36),
            new QuickNode("B22", 0, -48, "文文新闻", "人间之里", "event"),
            new QuickNode("B23", 8, -48, "村口补给", "人间之里", "power"),
            new QuickNode("B31", 24, -16, "蘑菇采集点", "魔法森林", "property", 240, 48),
            new QuickNode("B32", 32, -16, "魔法符卡点", "魔法森林", "draw"),
            new QuickNode("B33", 40, -16, "林间采集委托", "魔法森林", "commission"),
            new QuickNode("B41", 64, -8, "红魔馆花园", "雾之湖与红魔馆", "property", 140, 28),
            new QuickNode("B42", 64, 0, "图书整理委托", "雾之湖与红魔馆", "commission"),
            new QuickNode("B43", 64, 8, "湖畔休憩", "雾之湖与红魔馆", "power"),
            new QuickNode("B51", 24, 16, "虹龙洞交易点", "妖怪之山", "property", 200, 40),
            new QuickNode("B52", 24, 24, "山脚补给", "妖怪之山", "power"),
            new QuickNode("B53", 24, 32, "地下洞口", "妖怪之山", "gate"),
            new QuickNode("B61", 16, 56, "矿石交易点", "山麓与圣域", "property", 260, 52),
            new QuickNode("B62", 8, 56, "遗迹调查委托", "山麓与圣域", "commission"),
            new QuickNode("B63", 0, 56, "后户入口", "山麓与圣域", "gate"),
            new QuickNode("B71", -16, 40, "竹制工坊", "迷途竹林与永远亭", "property", 160, 32),
            new QuickNode("B72", -24, 40, "义诊补给", "迷途竹林与永远亭", "power"),
            new QuickNode("B73", -32, 40, "月面旅途入口", "迷途竹林与永远亭", "gate"),
            new QuickNode("B81", -56, 16, "无名之丘传闻", "寺院、花田与河畔", "event"),
            new QuickNode("B82", -56, 8, "寻宝委托", "寺院、花田与河畔", "commission"),
            new QuickNode("B83", -56, 0, "冥界入口", "寺院、花田与河畔", "gate"),
            new QuickNode("U00", 168, 0, "地下入口", "旧地狱", "gate"),
            new QuickNode("U01", 176, 0, "旧都街道", "旧地狱", "property", 140, 28),
            new QuickNode("U02", 184, 0, "旧都温泉", "旧地狱", "property", 160, 32),
            new QuickNode("U03", 192, 0, "勇仪酒宴", "旧地狱", "event"),
            new QuickNode("U04", 192, 8, "地灵殿前", "旧地狱", "property", 200, 40),
            new QuickNode("U05", 192, 16, "读心调查", "旧地狱", "fame"),
            new QuickNode("U06", 192, 24, "灼热工坊", "旧地狱", "property", 240, 48),
            new QuickNode("U07", 184, 24, "地底休憩", "旧地狱", "power"),
            new QuickNode("U08", 176, 24, "地下能源调查", "旧地狱", "fame"),
            new QuickNode("U09", 168, 24, "地灵符卡", "旧地狱", "draw"),
            new QuickNode("U10", 168, 16, "旧都送货", "旧地狱", "commission"),
            new QuickNode("U11", 168, 8, "火焰猫见闻", "旧地狱", "event"),
            new QuickNode("N00", 280, 0, "冥界石阶", "冥界", "gate"),
            new QuickNode("N01", 288, 0, "石阶茶屋", "冥界", "property", 150, 30),
            new QuickNode("N02", 296, 0, "幽灵渡廊", "冥界", "power"),
            new QuickNode("N03", 304, 0, "樱花庭院", "冥界", "commission"),
            new QuickNode("N04", 304, 8, "白玉楼门前", "冥界", "property", 180, 36),
            new QuickNode("N05", 304, 16, "庭师小径", "冥界", "fame"),
            new QuickNode("N06", 304, 24, "西行妖", "冥界", "commission"),
            new QuickNode("N07", 296, 24, "观樱茶席", "冥界", "property", 210, 42),
            new QuickNode("N08", 288, 24, "春雪回廊", "冥界", "event"),
            new QuickNode("N09", 280, 24, "幽蝶符札", "冥界", "draw"),
            new QuickNode("N10", 280, 16, "白玉楼膳房", "冥界", "property", 240, 48),
            new QuickNode("N11", 280, 8, "还春之庭", "冥界", "commission"),
        };
        public static readonly BoardGraph Graph;
        static GrandTourBoard()
        {
            var edges = new List<BoardEdge>();
            for (int i = 0; i < Nodes.Length; i++)
            {
                int next;
                if (i < 48) next = (i + 1) % 48;
                else if (i < Underground) next = (i - 48) % 3 == 2 ? (i - 48) / 3 * 6 + 2 : i + 1;
                else if (i >= Netherworld) next = Netherworld + (i - Netherworld + 1) % 12;
                else next = Underground + (i - Underground + 1) % 12;
                Nodes[i].Next = next;
                Add(i, next, EdgeKind.Main);
                if (i < 48 && i % 6 == 0)
                {
                    int branch = 48 + i / 6 * 3;
                    Nodes[i].Shortcut = branch;
                    Add(i, branch, EdgeKind.Shortcut);
                }
            }
            Graph = new BoardGraph(Nodes.Select(n => n.Id), edges);
            void Add(int from, int to, EdgeKind kind)
            {
                var a = Nodes[from]; var b = Nodes[to];
                edges.Add(new BoardEdge("e" + a.Id + "_" + b.Id, a.Id, b.Id, kind));
            }
        }
    }
}
