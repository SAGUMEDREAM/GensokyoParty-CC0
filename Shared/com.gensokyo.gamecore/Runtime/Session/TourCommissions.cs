// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;

namespace GP.Session
{
    public sealed partial class QuickMatch
    {
        readonly int[] lastInvestigationRound = new int[4], lastSupplyRound = new int[4];
        readonly bool[] workshopVoucher = new bool[4];
        readonly int[] spring = new int[4], heat = new int[4];
        public int SpringPower(int seat) => spring[seat];
        public int Heat(int seat) => heat[seat];
        int incidentType;
        public int IncidentProgress { get; private set; }
        public string IncidentName => !GrandTour || incidentType == 0 ? "红雾" : incidentType == 1 ? "春雪" : "永夜";
        public bool IncidentActive => !GrandTour || incidentType == 0 ? Mist : Round >= 3 && Round <= 4 && IncidentProgress < 3;
        public bool HasWorkshopVoucher(int seat) => workshopVoucher[seat];
        int InvestmentCost(int node) => Math.Max(0, EconomyUpgrade(node) - (workshopVoucher[ActiveSeat] ? 20 : 0));
        int EconomyUpgrade(int node) => GP.Domain.Economy.UpgradePrice(Board[node].Price, Levels[node]);

        void TourIncidentLanding(QuickNode tile)
        {
            if (!GrandTour || incidentType == 0 || !IncidentActive) return;
            if (tile.Kind == "fame" && lastInvestigationRound[ActiveSeat] != Round)
            {
                lastInvestigationRound[ActiveSeat] = Round;
                S.Fame++;
                IncidentProgress++;
                Note(IncidentName + "调查 +1名望 · " + IncidentProgress + "/3");
                if (IncidentProgress == 3) Note("异变解决");
            }
            if (incidentType == 2 && (tile.Kind == "start" || tile.Kind == "power") && lastSupplyRound[ActiveSeat] != Round)
            {
                lastSupplyRound[ActiveSeat] = Round;
                if (S.Power < 5) { S.Power++; Note("永夜补给 +1P"); }
            }
        }

        public static string CommissionTitle(string id)
        {
            switch (id)
            {
                case "B12": return "神社绘马";
                case "M08": return "铃奈庵整理";
                case "M10": return "鲵吞亭宴席";
                case "M07": return "寺子屋问答";
                case "M12": return "香霖堂鉴定";
                case "M14": return "雾雨魔法店";
                case "B42": return "红魔馆图书整理";
                case "M26": return "河童工坊试作";
                case "M25": return "九天瀑布采访";
                case "B51": return "虹龙洞卡市";
                case "B72": return "永远亭义诊";
                case "M46": return "太阳花田收集";
                case "M11": return "村民委托";
                case "B33": return "林间采集";
                case "B62": return "遗迹拓印";
                case "B82": return "河畔寻宝";
                case "U01": return "旧都炉铺供热";
                case "U02": return "温泉引热";
                case "U04": return "地灵殿供暖";
                case "U06": return "灼热工坊蓄热";
                case "U08": return "地下能源巡检";
                case "N03": return "庭院拾春";
                case "N06": return "西行妖花候";
                case "N10": return "白玉楼春膳";
                case "N11": return "送春还乡";
                case "M42": return "命莲寺寻宝";
                case "M04": return "神社宴会筹备";
                case "U10": return "旧都送货";
                default: return "";
            }
        }
        void Restock()
        {
            if (deck.Count != 0 || discard.Count == 0) return;
            deck.AddRange(discard); discard.Clear(); Shuffle(deck);
        }
        bool OpenCommission(QuickNode tile)
        {
            if (!GrandTour) return false;
            string title = CommissionTitle(tile.Id);
            if (title.Length == 0) return false;
            if (!ExpandedTour && (tile.Id=="M04" || tile.Id=="M42" || N>=72 && tile.Id!="U10")) return false;
            if (tile.Id == "M08" || tile.Id == "M12" || tile.Id == "M14" || tile.Id == "B51") Restock();
            LastEvent = title;
            Note(title);
            Phase = "commission";
            return true;
        }
        void CommissionOptions(Action<string,string> add)
        {
            var tile = Board[N];
            switch (tile.Id)
            {
                case "B12":
                    if (S.Wallet.CanSpend(30)) add("c-donate","奉纳绘马 · 30币换1名望");
                    break;
                case "M08":
                    if (S.Hand.Count < 3 && deck.Count > 0) add("c-card","整理书架 · 领取"+deck[deck.Count-1]);
                    add("c-cash","登记藏书 · +30币"); break;
                case "M10":
                    if (S.Power < 5 && S.Wallet.CanSpend(30)) add("c-meal","享用宴席 · 30币恢复1P");
                    break;
                case "M07":
                    add("c-fame","经营问答 · 名望计入最终得分？是");
                    add("c-wrong","回答「否」"); break;
                case "M12":
                    if (deck.Count > 0) for (int i=0;i<S.Hand.Count;i++)
                        add("exchange:"+i,"鉴定"+S.Hand[i]+" · 换一张符卡");
                    break;
                case "M14": case "B51":
                    int price=tile.Id=="B51"?35:0;
                    if (S.Hand.Count<3 && S.Wallet.CanSpend(price))
                        for (int i=0;i<Math.Min(2,deck.Count);i++)
                            add("pick:"+i,deck[deck.Count-1-i]+(price>0?" · 35币":" · 领取"));
                    break;
                case "B42":
                    if(S.Power>0){ add("c-study","整理魔导书 · 1P换1名望"); add("c-shelve","修复书架 · 1P换40币"); }
                    break;
                case "M26":
                    if(!workshopVoucher[ActiveSeat]) add("c-voucher","试作工具 · 下次扩建减20币");
                    break;
                case "M25": add("c-fame","采访瀑布巡守 · +1名望"); break;
                case "B72":
                    if(S.Power<5) add("c-heal","接受义诊 · 恢复1P");
                    break;
                case "M46": add("c-fame","记录向日葵花期 · +1名望"); break;
                case "M11": add("c-cash","帮村民运货 · +30币"); break;
                case "B33": add("c-cash","交付食用菌 · +30币"); break;
                case "B62": add("c-fame","完成遗迹拓印 · +1名望"); break;
                case "B82": add("c-cash","打捞沉箱 · +30币"); break;
                case "U06": case "U08":
                    if(heat[ActiveSeat]<3)add("c-heat","巡检炉心 · 蓄1份地热");
                    break;
                case "U01": case "U02": case "U04":
                    if(heat[ActiveSeat]>0)add("c-supply","交付地热 · 70币"+(tile.Id=="U04"?"与1名望":""));
                    else if(S.Power>0)add("c-stoke","添薪蓄热 · 1P换1份地热");
                    break;
                case "N03": case "N10":
                    if(spring[ActiveSeat]<3)add("c-spring","收集散落的春度 · +1");
                    break;
                case "N06": case "N11":
                    if(spring[ActiveSeat]>0)add("c-bloom","归还春度 · 1春度换2名望");
                    else if(spring[ActiveSeat]<3)add("c-spring","采集春之碎片 · +1春度");
                    break;
                case "M42": add("c-cash","拾回宝船残片 · +30币");break;
                case "M04": if(S.Wallet.CanSpend(30))add("c-donate","添办宴席 · 30币换1名望");break;
                case "U10": add("c-cash","交付地热矿样 · +30币"); break;
            }
            add("pass",tile.Price>0?"跳过委托 · 处理地产":"离开");
        }
        void ResolveCommission(string id,int index,long now)
        {
            var tile=Board[N];
            LastEvent=CommissionTitle(tile.Id);
            Note(LastEvent);
            if(id!="pass" && id!="c-wrong") discoveredInteractions.Add(tile.Id);
            switch(id)
            {
                case "c-heat": heat[ActiveSeat]++; Note("地热 +1");break;
                case "c-stoke": S.Power--;heat[ActiveSeat]++;Note("−1P / 地热 +1");break;
                case "c-supply": heat[ActiveSeat]--;S.Wallet=S.Wallet.Credit(70);if(tile.Id=="U04")S.Fame++;Note("交付地热 +70币"+(tile.Id=="U04"?" / +1名望":""));break;
                case "c-spring": spring[ActiveSeat]++;Note("春度 +1");break;
                case "c-bloom": spring[ActiveSeat]--;S.Fame+=2;Note("春度 −1 / +2名望");break;
                case "c-donate": S.Wallet=S.Wallet.Spend(30); S.Fame++; Note("−30币 / +1名望"); break;
                case "c-card": S.Hand.Add(Pop(deck)); Note("获得"+S.Hand[S.Hand.Count-1]); break;
                case "c-cash": S.Wallet=S.Wallet.Credit(30); Note("+30币"); break;
                case "c-meal": S.Wallet=S.Wallet.Spend(30); S.Power++; Note("−30币 / +1P"); break;
                case "c-fame": S.Fame++; Note("+1名望"); break;
                case "c-wrong": Note("名望计入最终得分"); break;
                case "c-study": S.Power--; S.Fame++; Note("−1P / +1名望"); break;
                case "c-shelve": S.Power--; S.Wallet=S.Wallet.Credit(40); Note("−1P / +40币"); break;
                case "c-voucher": workshopVoucher[ActiveSeat]=true; Note("已领扩建优惠 · 使用前有效"); break;
                case "c-heal": S.Power++; Note("+1P"); break;
                case "pass": Note("略过"); break;
                default:
                    if(id.StartsWith("exchange:",StringComparison.Ordinal))
                    {
                        discard.Add(S.Hand[index]); S.Hand[index]=Pop(deck); Note("换得"+S.Hand[index]);
                    }
                    else if(id.StartsWith("pick:",StringComparison.Ordinal))
                    {
                        int pos=deck.Count-1-index;
                        S.Hand.Add(deck[pos]); Note("获得"+deck[pos]); deck.RemoveAt(pos);
                        if(tile.Id=="B51"){ S.Wallet=S.Wallet.Spend(35); Note("−35币"); }
                    }
                    else throw new InvalidOperationException("Unknown commission action "+id);
                    break;
            }
            if(tile.Price>0) ResolveTile(now,tile);
            else End(now);
        }
    }
}
