// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace GP.Session
{
    [Serializable] public sealed class StageCommand
    {
        public string code="",token="",requestId="",decisionId="",action="";
        public string protocol="",resources="",rules="",sessionId="";
        public long version;
    }
    [Serializable] public sealed class StageAction { public string id="",label=""; }
    [Serializable] public sealed class StagePublicSeat
    {
        public int seat,cash,power,fame,score,rank,node,eliminatedTurn;
        public bool claimed,ready,eliminated;
        public string character="",place="",commission="";
    }
    [Serializable] public sealed class StageView
    {
        public bool ok,accepted,retry,started,finished,paused,busy,finalRound;
        public string error="",token="",decisionId="",phase="lobby",message="",rules=QuickMatch.StageRuleset;
        public int seat=-1,active,decisionSeat,round,roundLimit=12,seconds;
        public long version;
        public string sessionId="";
        public string[] hand=Array.Empty<string>(),cardHelp=Array.Empty<string>();
        public StageAction[] actions=Array.Empty<StageAction>();
        public StagePublicSeat[] seats=Array.Empty<StagePublicSeat>();
    }
    // Called exclusively by the authority thread; transport only carries these private projections.
    public sealed class StageRoom
    {
        static readonly string[] Heroes={"reimu","sakuya","youmu","yukari"};
        readonly string[] codes=new string[4],tokens={"","","",""},characters=(string[])Heroes.Clone();
        readonly bool[] ready=new bool[4];
        readonly Dictionary<string,bool> requests=new Dictionary<string,bool>();
        public QuickMatch Match { get; private set; } = null!;
        public bool Paused { get; private set; }
        public long Version { get; private set; }
        public string SessionId { get; } = Secret(12);
        public string Code(int seat)=>codes[seat];
        public string Character(int seat)=>characters[seat];
        public bool IsReady(int seat)=>ready[seat];
        public StageRoom(){for(int i=0;i<4;i++)Rebind(i);}
        static string Secret(int bytes){var b=new byte[bytes];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return BitConverter.ToString(b).Replace("-","");}
        public void Rebind(int seat){codes[seat]=Secret(4);tokens[seat]="";ready[seat]=false;Version++;}
        public void Start(int seed,long now){if(Match!=null)return;Match=new QuickMatch(seed,characters,now,12,true,false,true);Version++;}
        public void Attach(QuickMatch match){if(!match.Stage)throw new ArgumentException("Stage only");Match=match;Version++;}
        public void SetPaused(bool value){Paused=value;Version++;}
        public StageView Claim(string code,long now)
        {
            int seat=Array.IndexOf(codes,code.ToUpperInvariant());
            if(seat<0||tokens[seat].Length>0)return new StageView{error="席位码无效或已使用，请联系主持换码"};
            tokens[seat]=Secret(24);codes[seat]="";Version++;
            var view=View(tokens[seat],now);view.token=tokens[seat];return view;
        }
        public void Changed(){Version++;}
        public string DecisionId=>Match==null?"lobby:"+Version:Match.Turn+":"+Match.Phase+":"+Match.Revision;
        public StageView Action(StageCommand command,long now,Func<string,bool> submit,bool busy)
        {
            int seat=Array.IndexOf(tokens,command.token);
            if(seat<0||string.IsNullOrEmpty(command.token))return new StageView{error="请重新认领席位"};
            if(string.IsNullOrEmpty(command.requestId)||command.requestId.Length>80)return new StageView{error="缺少有效请求编号"};
            string key=command.token+":"+command.requestId;
            if(requests.TryGetValue(key,out bool accepted)){var repeat=View(command.token,now);repeat.accepted=accepted;repeat.retry=true;return repeat;}
            bool valid=!Paused&&!busy&&command.version==Version&&command.decisionId==DecisionId;
            if(valid&&Match==null){
                if(command.action=="ready"){ready[seat]=true;Version++;}
                else if(command.action.StartsWith("hero:",StringComparison.Ordinal)&&int.TryParse(command.action.Substring(5),out int hero)&&hero>=0&&hero<4){
                    int other=Array.IndexOf(characters,Heroes[hero]);string previous=characters[seat];characters[seat]=Heroes[hero];characters[other]=previous;ready[seat]=false;ready[other]=false;Version++;
                }else valid=false;
            }else if(valid){valid=seat==Match.DecisionSeat&&!Match.Eliminated(seat)&&submit(command.action);if(valid)Version++;}
            requests[key]=valid;
            var view=View(command.token,now,busy);view.accepted=valid;
            if(!valid)view.error="当前选择已过期、正在演出或已暂停，请使用刷新后的选项";
            return view;
        }
        public StageView View(string token,long now,bool busy=false)
        {
            int seat=string.IsNullOrEmpty(token)?-1:Array.IndexOf(tokens,token);
            if(seat<0)return new StageView{error="请用席位码入场"};
            return Project(seat,now,busy);
        }
        public StageView PublicView(long now,bool busy=false)
        {
            var view=Project(0,now,busy);
            view.seat=-1;view.hand=Array.Empty<string>();view.cardHelp=Array.Empty<string>();view.actions=Array.Empty<StageAction>();
            return view;
        }
        StageView Project(int seat,long now,bool busy)
        {
            var g=Match;
            var view=new StageView{ok=true,seat=seat,version=Version,sessionId=SessionId,decisionId=DecisionId,started=g!=null,paused=Paused,busy=busy};
            view.seats=Enumerable.Range(0,4).Select(i=>new StagePublicSeat{
                seat=i,character=g==null?characters[i]:g.Seats[i].Character,claimed=tokens[i].Length>0,ready=ready[i],
                cash=g?.Seats[i].Cash??0,power=g?.Seats[i].Power??0,fame=g?.Seats[i].Fame??0,score=g?.Score(i)??0,rank=g?.Rank(i)??0,
                node=g?.Seats[i].Node??0,place=g==null?"博丽神社":g.Board[g.Seats[i].Node].Name,
                eliminated=g!=null&&g.Eliminated(i),eliminatedTurn=g?.EliminatedTurn(i)??-1,commission=g==null?"":g.CommissionStatus(i)
            }).ToArray();
            if(g==null){view.actions=new[]{new StageAction{id="ready",label="准备"}}.Concat(Heroes.Select((h,i)=>new StageAction{id="hero:"+i,label="选择 "+h})).ToArray();return view;}
            view.active=g.ActiveSeat;view.decisionSeat=g.DecisionSeat;view.round=g.Round;view.phase=g.Phase;view.message=g.Message;view.finished=g.Finished;view.finalRound=g.FinalRound;
            view.seconds=(int)Math.Max(0,(g.DeadlineMs-now-(g.Phase=="response"?0:2000)+999)/1000);
            view.hand=g.Seats[seat].Hand.ToArray();view.cardHelp=view.hand.Select(card=>QuickMatch.CardText(card,true)).ToArray();
            if(!Paused&&!busy&&!g.Finished&&g.DecisionSeat==seat&&!g.Eliminated(seat))view.actions=g.Options.Select(o=>new StageAction{id=o.Id,label=o.Label}).ToArray();
            return view;
        }
    }
}
