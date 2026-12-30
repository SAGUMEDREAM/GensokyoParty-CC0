// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GP.Session
{
    public sealed partial class QuickMatch
    {
        // Journal only accepted inputs; time is relative to the authoritative seat deadline.
        public bool Act(string id,long nowMs,long expectedRevision) => Revision==expectedRevision && Act(id,nowMs);
        int tourSeed;
        readonly List<string> tourJournal = new List<string>();
        static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);
        void RecordTourInput(string id,long now)
        {
            if (!GrandTour) return;
            long elapsed = Math.Min(BudgetMs,now-(DeadlineMs-BudgetMs));
            tourJournal.Add(Number(elapsed)+" "+id);
        }
        public string SaveGrandTour(long nowMs)
        {
            if (!GrandTour) throw new InvalidOperationException("Only grand tour matches use this save format.");
            var saved=new StringBuilder(legacyTour?"GPGT-1\n":"GPGT-2\n");
            saved.Append(Number(tourSeed)).Append(' ').Append(Number(RoundLimit)).Append(' ').Append(shortcuts?"1":"0").Append('\n');
            saved.Append(string.Join(" ",Array.ConvertAll(Seats,s=>s.Character))).Append('\n');
            long elapsed = Math.Min(BudgetMs,Math.Max(lastTime,nowMs)-(DeadlineMs-BudgetMs));
            saved.Append(Number(Math.Max(0,elapsed))).Append('\n');
            foreach(string entry in tourJournal)saved.Append(entry).Append('\n');
            return saved.ToString();
        }

        public static QuickMatch LoadGrandTour(string data,long nowMs)
        {
            if (nowMs<0 || nowMs>long.MaxValue-BudgetMs) throw new ArgumentOutOfRangeException(nameof(nowMs));
            if (data==null || data.Length>1000000) throw new FormatException("存档大小无效");
            var lines=data.Replace("\r\n","\n").TrimEnd('\n').Split('\n');
            if(lines.Length<4 || lines.Length>4096 || (lines[0]!="GPGT-1" && lines[0]!="GPGT-2")) throw new FormatException("存档格式不兼容");
            var config=lines[1].Split(' ');
            if(config.Length!=3 || !int.TryParse(config[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out int seed) ||
               !int.TryParse(config[1],NumberStyles.None,CultureInfo.InvariantCulture,out int rounds) ||
               (rounds!=12&&rounds!=16&&rounds!=20) || (config[2]!="0"&&config[2]!="1"))throw new FormatException("地图配置无效");
            var characters=lines[2].Split(' ');
            if(characters.Length!=4 || Array.Exists(characters,c=>Array.IndexOf(Characters,c)<0))throw new FormatException("席位配置无效");
            if(!int.TryParse(lines[3],NumberStyles.None,CultureInfo.InvariantCulture,out int paused) || paused>BudgetMs)throw new FormatException("回合时间无效");
            var game=new QuickMatch(seed,characters,0,rounds,config[2]=="1",true);
            game.legacyTour=lines[0]=="GPGT-1";
            for(int i=4;i<lines.Length;i++)
            {
                var command=lines[i].Split(' ');
                if(command.Length!=2 || !int.TryParse(command[0],NumberStyles.None,CultureInfo.InvariantCulture,out int elapsed) || elapsed>BudgetMs || game.Finished)throw new FormatException("行动记录无效");
                long at=game.DeadlineMs-BudgetMs+elapsed;
                if(command[1]=="timeout"){
                    long before=game.Revision;game.Timeout(at);
                    if(game.Revision!=before+1)throw new FormatException("托管记录无效");
                }else if(!game.Act(command[1],at))throw new FormatException("非法或过期行动");
            }
            long start=game.DeadlineMs-BudgetMs;
            if(!game.Finished && (game.lastTime-start)>paused)throw new FormatException("时钟记录不一致");
            long previousElapsed=Math.Min(BudgetMs,game.lastTime-start);
            game.DeadlineMs=nowMs+(BudgetMs-paused);
            game.lastTime=nowMs-paused+previousElapsed;
            return game;
        }
    }
}

