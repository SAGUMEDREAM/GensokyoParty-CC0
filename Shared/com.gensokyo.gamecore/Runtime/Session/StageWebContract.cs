// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;

namespace GP.Session
{
    public static class StageWebContract
    {
        public const string Protocol="stage-web-v1",Resources="stage-web-20261224.1";
        public static string Validate(StageCommand command,StageView current)
        {
            if(command.protocol!=Protocol)return "连接协议已更新，请重新载入";
            if(command.resources!=Resources)return "游戏资源已更新，请重新载入";
            if(command.rules!=QuickMatch.StageRuleset)return "规则版本不一致，请重新载入";
            if(command.sessionId!=current.sessionId)return "房间已重开，请重新入场";
            return "";
        }
    }
    [Serializable] public sealed class StagePresentationEvent
    {
        public int sequence,turn,seat,decisionSeat,from,raw,steps;
        public string action="",phase="",beforePhase="",message="";
        public int[] path=Array.Empty<int>(),nodes=Array.Empty<int>(),cash=Array.Empty<int>(),beforeCash=Array.Empty<int>();
    }
    public sealed class StageWebBatch
    {
        public bool reset,ignored;
        public StagePresentationEvent[] events=Array.Empty<StagePresentationEvent>();
    }
    // A cursor over public, already executed actions. It never advances game rules.
    public sealed class StageWebTimeline
    {
        string session="",stream="",decision="";
        long version=-1;
        int sequence;
        public StageWebBatch Apply(StagePortraitSnapshot snapshot,bool resume=false)
        {
            var state=snapshot.state;
            var events=snapshot.events??Array.Empty<StagePresentationEvent>();
            if(session==state.sessionId&&state.version<version)return new StageWebBatch{ignored=true};
            var fresh=events.Where(e=>e.sequence>sequence).ToArray();
            bool urgent=state.phase=="response"&&state.decisionSeat==state.seat&&decision!=state.decisionId;
            bool reset=resume||session!=state.sessionId||stream!=snapshot.streamId||version<0||urgent||
                (fresh.Length>0&&fresh[0].sequence!=sequence+1);
            session=state.sessionId;stream=snapshot.streamId;version=state.version;decision=state.decisionId;
            if(events.Length>0)sequence=events[events.Length-1].sequence;
            else if(reset)sequence=0;
            return new StageWebBatch{reset=reset,events=reset?Array.Empty<StagePresentationEvent>():fresh};
        }
    }
}
