// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using GP.Session;
using UnityEngine;

namespace GensokyoParty.Quick36
{
    /// <summary>Event sheets for the public screen: what just happened, to whom, and what it changed.</summary>
    public sealed partial class Quick36Game
    {
        sealed class StageNotice { public string Seal,Title,Story,Outcome; public Color Tone; public int Seat=-1; }
        static readonly Color Moss=new Color32(77,122,86,255),Indigo=new Color32(62,101,144,255),Ochre=new Color32(176,122,48,255),Violet=new Color32(109,90,147,255);
        static readonly Dictionary<string,(string seal,string story,Color tone)> StageEvents=new Dictionary<string,(string,string,Color)>{
            {"神社赛钱箱",("赛","赛钱箱又是空的。灵梦站在旁边，看着路过的你。",Ochre)},
            {"西行妖盛开",("樱","西行妖开了几分，路过的人都记住了你的名字。",Violet)},
            {"文文新闻",("报","射命丸文塞来一份号外，里面夹着一张符卡。",Indigo)},
            {"永远亭义诊",("诊","永琳今天免费看诊，喝完药精神好多了。",Moss)},
            {"河童发明",("械","荷取按下了新机器的开关，谁也不知道会怎样。",Indigo)},
            {"幽幽子食欲",("食","幽幽子逛到摊前，把点心一样不剩地吃完了。",Violet)},
        };
        readonly Queue<StageNotice> stageNotices=new Queue<StageNotice>();
        StageNotice stageNotice;
        float stageNoticeUntil;
        bool stageFinalSeen;
        int stageRentSeen=2;
        RectTransform noticePanel;

        void ResetStageNotices(){stageNotices.Clear();stageNotice=null;stageNoticeUntil=0;stageFinalSeen=false;stageRentSeen=2;}
        void QueueStageEvent(int actor)
        {
            if(!StageEvents.TryGetValue(Match.LastEvent,out var sheetText))return;
            // The rules report the consequence after the event's own name.
            int at=Match.Message.IndexOf(Match.LastEvent,StringComparison.Ordinal);
            string outcome=at<0?"":Match.Message.Substring(at+Match.LastEvent.Length).Trim(' ','·').Replace(Match.LastEvent+" ","");
            // An event can close a round; that round's own announcement gets its own card.
            int next=outcome.IndexOf("第",StringComparison.Ordinal);if(next>=0)outcome=outcome.Substring(0,next).Trim(' ','·');
            stageNotices.Enqueue(new StageNotice{Seal=sheetText.seal,Title=Match.LastEvent,Story=sheetText.story,Tone=sheetText.tone,Seat=actor,
                Outcome=outcome.Length>0?outcome:Match.Phase=="event"?"投 50 币，得 1 名望和 2 灵力":""});
        }
        void QueueStageMilestones()
        {
            int halves=QuickMatch.StageRentHalves(Match.Round);
            if(halves!=stageRentSeen){
                stageRentSeen=halves;bool peak=Match.Round>=QuickMatch.StagePeakRound;
                stageNotices.Enqueue(peak?
                    new StageNotice{Seal="盛",Title="人潮最盛",Story="最后三轮，参道上挤满了游客，各家店铺都在加价。",Outcome=QuickMatch.StageRentTrend(Match.Round)+" · 留足现金再落脚",Tone=FestivalPrint.Red}:
                    new StageNotice{Seal="市",Title="行情上涨",Story="巡游过半，来幻想乡的人多了，店家换上了新价牌。",Outcome=QuickMatch.StageRentTrend(Match.Round)+" · 末位每回合多领 "+QuickMatch.StageRelief+" 币",Tone=Ochre});
            }
            if(Match.FinalRound&&!stageFinalSeen){
                stageFinalSeen=true;
                stageNotices.Enqueue(new StageNotice{Seal="终",Title="最后一轮",Story="走完这一轮就结算，手里的地和现金都算数。",Outcome="总资产最高者获胜",Tone=FestivalPrint.Red});
            }
        }
        void QueueStageMist(bool solved)
        {
            stageNotices.Enqueue(solved?
                new StageNotice{Seal="晴",Title="红雾散去",Story="两次调查找到了源头，天空重新亮了起来。",Outcome="红魔馆租金恢复 · 出力的人各得 50 币",Tone=Moss}:
                new StageNotice{Seal="雾",Title="红雾异变",Story="红雾从湖对岸漫过来。停在调查点或红魔馆，就能出一份力。",Outcome="本轮红魔馆租金 +25% · 调查 0 / 2",Tone=FestivalPrint.Red});
        }
        void AdvanceStageNotice()
        {
            bool held=stageNotice!=null&&Match.Phase=="event"&&stageNotices.Count==0;
            if(Moving||awaitingArrival||held||stageNotice!=null&&Time.unscaledTime<stageNoticeUntil)return;
            if(stageNotice==null&&stageNotices.Count==0)return;
            stageNotice=stageNotices.Count>0?stageNotices.Dequeue():null;
            stageNoticeUntil=Time.unscaledTime+(fast?1.6f:4.6f);
            // Leave the hall a moment to read before a computer seat moves on.
            if(stageNotice!=null&&!fast)nextAi=Mathf.Max(nextAi,Time.unscaledTime+2.2f);
            DrawStageNotice();
        }
        void DrawStageNotice()
        {
            if(noticePanel){noticePanel.gameObject.SetActive(false);Destroy(noticePanel.gameObject);}
            if(stageNotice==null||hand&&stageSolo||stageTools||stageGuide||!sheet||Finished)return;
            var page=Paper(sheet,"StageCard",1018,206,566,232).transform;page.name="StageEvent";noticePanel=(RectTransform)page;
            Wash(page,"Event pigment",3,3,150,223,stageNotice.Tone);
            var glyph=Text(page,stageNotice.Seal,3,20,150,140,60,Cream,true,true);
            glyph.font=FestivalPrint.Brush(Art.Font);glyph.enableAutoSizing=false;glyph.fontSize=124;
            if(stageNotice.Seat>=0)Text(page,StageSeat(stageNotice.Seat).Substring(4),3,176,150,36,20,Cream,true,true);
            Text(page,stageNotice.Title,174,14,370,50,34,Ink,true);
            Text(page,stageNotice.Story,174,66,370,78,20,Plum).textWrappingMode=TMPro.TextWrappingModes.Normal;
            Band(page,"Outcome rule",174,152,370,2,FestivalPrint.Sumi);
            Text(page,stageNotice.Outcome,174,160,370,52,24,Ink,true).color=stageNotice.Tone;
        }
    }
}
