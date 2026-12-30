// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using System.Text.RegularExpressions;
using GP.Session;

static class LengthSurvey
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    public static void Run(string[] roles)
    {
        foreach(int invalid in new[]{-1,0,4,6,9,11,int.MaxValue}){
            try { new QuickMatch(0,roles,0,invalid); }
            catch(ArgumentOutOfRangeException) { continue; }
            throw new Exception("Accepted invalid round limit "+invalid);
        }
        foreach(int rounds in new[]{5,8,10}){
            int purchases=0,upgrades=0,rents=0,tolls=0,tollCoins=0,fame=0,skills=0,cards=0,decisions=0,gap=0;
            int rentCoins=0,famousSeats=0,tiedFameLeads=0;
            for(int seed=0;seed<128;seed++){
                var match=new QuickMatch(seed,roles,0,rounds);
                Check(match.RoundLimit==rounds&&match.TotalTurns==4*rounds,"mode settings");
                long now=0;
                while(!match.Finished){
                    Check(match.Round==match.Turn/4+1&&match.ActiveSeat==match.Turn%4&&match.Mist==(match.Round==2),"round timeline");
                    var action=match.AiChoice();
                    switch(action.Split(':')[0]){
                        case "gap":case "plus":case "minus":case "reimu":case "youmu":skills++;break;
                        case "wind":case "charm":case "spark":case "license":cards++;break;
                    }
                    Check(match.Act(action,++now)&&now<match.TotalTurns*12,"invalid or stuck AI");
                    var rent=Regex.Match(match.Message,@"支付\S+?租金 (\d+)币");
                    if(rent.Success)rentCoins+=int.Parse(rent.Groups[1].Value);
                }
                famousSeats+=match.Seats.Count(s=>s.Fame>0);
                int topFame=match.Seats.Max(s=>s.Fame);
                if(match.Seats.Count(s=>s.Fame==topFame)>1)tiedFameLeads++;
                Check(match.Turn==4*rounds&&match.Round==rounds&&match.ActiveSeat==3,"terminal state");
                Check(!match.Act("roll",now)&&match.Options.Count==0,"finished input");
                var scores=Enumerable.Range(0,4).Select(match.Score).ToArray();
                Check(Enumerable.Range(0,4).Where(s=>match.Rank(s)==1).Any(s=>scores[s]==scores.Max()),"ranking");
                decisions+=(int)now;purchases+=match.Purchases;upgrades+=match.Upgrades;rents+=match.RentPayments;
                tolls+=match.TollPayments;tollCoins+=match.TollRevenue;fame+=match.Seats.Sum(s=>s.Fame);gap+=scores.Max()-scores.Min();
            }
            var idle=new QuickMatch(19,roles,0,rounds,shortcutsOpen:false);
            for(int turn=0;turn<idle.TotalTurns;turn++){
                idle.Timeout(idle.DeadlineMs-2001);Check(idle.Turn==turn,"early timeout");
                idle.Timeout(idle.DeadlineMs-2000);Check(idle.Turn==turn+1&&idle.Finished==(turn+1==idle.TotalTurns),"timeout turn");
            }
            long revision=idle.Revision;idle.Timeout(idle.DeadlineMs);Check(idle.Revision==revision,"result immutable");
            Console.WriteLine($"length={rounds} seeds=0..127 mean/game buys={purchases/128.0:F2} upgrades={upgrades/128.0:F2} rents={rents/128.0:F2} tolls={tolls/128.0:F2} tollCoins={tollCoins/128.0:F2} skills={skills/128.0:F2} cards={cards/128.0:F2} fame={fame/128.0:F2} decisions={decisions/128.0:F2} firstLastScoreGap={gap/128.0:F2} rentAndTollCoins={(rentCoins+tollCoins)/128.0:F2} seatsWithFame={famousSeats/128.0:F2} tiedFameLeads={tiedFameLeads}/128");
        }
    }
}
