// SPDX-License-Identifier: CC0-1.0
using System.Collections.Generic;
using System.Linq;

namespace GP.Play01
{
    // Single locale table for this slice; stable keys, no OS font or locale dependency.
    public static class Play01Text
    {
        private static readonly Dictionary<string,string> Zh=new Dictionary<string,string>
        {
            ["title"]="东方幻想巡游",["subtitle"]="GENSOKYO PARTY",["local"]="本地巡游 · 1 位玩家 + 3 位电脑",
            ["select"]="选择你的旅伴",["start"]="开始巡游",["again"]="再来一局",["back"]="返回选角",
            ["scope"]="经营玩法试玩 · 角色技能、符卡与异变将在后续开放",
            ["how"]="掷骰前进，购买经营权，收取通行费。五轮后总资产最高者获胜。",
            ["turn"]="第 {0} / 5 轮    ·    {1} 的回合",["timer"]="{0:0} 秒",["you"]="你",["ai"]="电脑",
            ["seat"]="{0}  ·  {1}", ["cash"]="现金  {0}",["debt"]="欠款  {0}",["stats"]="灵力 {0}   名望 {1}   经营 {2}",
            ["roll"]="掷骰子",["rollHint"]="选择路线，去探索下一处地点。",["dice"]="掷出了 {0} 点",
            ["route"]="选择前进路线",["main"]="主路 → {0}",["shortcut"]="捷径 → {0}",
            ["buy"]="购买 {0} · {1}",["upgrade"]="升级 {0} LV{1} · {2}",["pass"]="离开",
            ["offer"]="经营权 {0}    基础租金 {1}",["owned"]="{0} 经营 · LV{1}\n当前通行费 {2}",
            ["purchase"]="{0} 以 {1} 币经营了 {2}",["upgraded"]="{0} 升级了 {1}，花费 {2}",
            ["rent"]="{0} 向 {1} 支付通行费 {2}",["arrived"]="{0} 抵达 {1}",
            ["income"]="每回合 +100 币、+1 灵力；收入先偿还欠款。",["cannot"]="现金不足或仍有欠款，暂时无法交易。",
            ["thinking"]="{0} 正在行动…",["wait"]="旅伴正在前进…",["finish"]="本次巡游结束",
            ["winner"]="第 1 名：{0}",["resultRow"]="第 {0} 名    {1}    {2} 分",
            ["breakdown"]="现金 {0} + 经营 {1} + 升级折算 {2} + 名望 {3} − 欠款 {4}",
            ["scoring"]="总分 = 现金 + 实付经营成本 + 升级成本的 75% + 名望×50 − 欠款；同分依次比名望、现金，仍同则并列。",
            ["fast"]="加速演出",["normal"]="常速演出",["soundOn"]="音效开",["soundOff"]="音效关",
            ["prototypeNode"]="此格的事件 / 符卡将在后续切片开放。",["fame"]="{0} 完成调查，名望 +1",
            ["power"]="{0} 恢复了 {1} 灵力",["timeout"]="回合时间已到，自动完成主路并跳过可选交易。",
            ["rankLive"]="当前领先  {0}",["nodeBadge"]="{0}\n{1}",
            ["character.reimu"]="博丽灵梦",["character.marisa"]="雾雨魔理沙",["character.sakuya"]="十六夜咲夜",["character.cirno"]="琪露诺",
            ["character.sanae"]="东风谷早苗",["character.youmu"]="魂魄妖梦",["character.nitori"]="河城荷取",["character.yukari"]="八云紫",
            ["node.00"]="博丽神社",["node.01"]="商业街",["node.02"]="寺子屋",["node.03"]="林间歇脚处",
            ["node.04"]="雾雨魔法店",["node.05"]="香霖堂",["node.06"]="灵力泉",["node.07"]="红魔馆庭院",
            ["node.08"]="大图书馆",["node.09"]="山脚驿站",["node.10"]="河童工坊",["node.11"]="守矢参道",
            ["node.12"]="能力卡市场",["node.13"]="竹林小径",["node.14"]="永远亭药房",["node.15"]="地底入口",
            ["node.16"]="旧都集市",["node.17"]="地灵殿前庭",["node.18"]="异变调查点",["node.19"]="冥界入口",
            ["node.20"]="白玉楼庭院",["node.21"]="寺院市集",["node.22"]="寺院参道",["node.23"]="神社茶歇",
            ["region.human-village"]="人间之里",["region.magic-forest"]="魔法森林",["region.scarlet-mansion"]="雾之湖 · 红魔馆",
            ["region.youkai-mountain"]="妖怪之山",["region.bamboo-forest"]="迷途竹林",["region.old-hell"]="旧地狱",
            ["region.netherworld"]="冥界入口（示意）",["region.myouren-temple"]="命莲寺",["region.hakurei-shrine"]="博丽神社",
            ["mapNote"]="幻想乡相对方位示意 · 路线按桌游拓扑连接",
            ["legend"]="棋格：编号·标价　/　归属席位+等级；点击可查看地点",
        };
        public static string T(string key,params object[] args)=>args.Length==0?Zh[key]:string.Format(Zh[key],args);
        public static string AllText=>string.Concat(Zh.Values)+"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-/()+%:., 　·";
    }
}
