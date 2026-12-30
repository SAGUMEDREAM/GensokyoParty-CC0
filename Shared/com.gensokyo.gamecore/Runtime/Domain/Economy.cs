// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace GP.Domain
{
    public readonly struct Wallet
    {
        public Wallet(int cash,int debt)
        {
            if(cash<0||debt<0||(cash>0&&debt>0))throw new ArgumentOutOfRangeException(nameof(cash));
            Cash=cash;Debt=debt;
        }
        public int Cash {get;}
        public int Debt {get;}
        public bool CanSpend(int amount)=>amount>=0&&Debt==0&&Cash>=amount;
        public Wallet Spend(int amount)=>CanSpend(amount)?new Wallet(Cash-amount,0):throw new InvalidOperationException("Insufficient cash or outstanding debt.");
        public Wallet Credit(int amount)
        {
            if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));
            int repayment=Math.Min(Debt,amount);
            return new Wallet(checked(Cash+amount-repayment),Debt-repayment);
        }
        public Wallet PayRent(int amount)
        {
            if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));
            return new Wallet(Math.Max(0,Cash-amount),checked(Debt+Math.Max(0,amount-Cash)));
        }
    }
    public sealed class PropertyDefinition
    {
        public PropertyDefinition(string node,string region,string name,int price,int rent)
        {
            if(string.IsNullOrWhiteSpace(node)||string.IsNullOrWhiteSpace(region)||string.IsNullOrWhiteSpace(name)||price<1||price>100000||rent<0||rent>10000)
                throw new ArgumentException("Invalid property definition.");
            Node=node;Region=region;Name=name;Price=price;Rent=rent;
        }
        public string Node {get;}
        public string Region {get;}
        public string Name {get;}
        public int Price {get;}
        public int Rent {get;}
    }
    public sealed class ScoreEntry
    {
        public ScoreEntry(int seat,int score,int fame,int cash,int rank=0){Seat=seat;Score=score;Fame=fame;Cash=cash;Rank=rank;}
        public int Seat {get;}
        public int Score {get;}
        public int Fame {get;}
        public int Cash {get;}
        public int Rank {get;}
    }
    public static class Economy
    {
        public static int UpgradePrice(int price,int currentLevel)=>currentLevel==1?checked((price+1)/2):currentLevel==2?checked((price*3+3)/4):throw new ArgumentOutOfRangeException(nameof(currentLevel));
        public static int Rent(int baseRent,int level,bool regionOwned)
        {
            if(baseRent<0||level<1||level>3)throw new ArgumentOutOfRangeException(nameof(level));
            return (int)Math.Min(250,(long)baseRent*level*(regionOwned?5:4)/4);
        }
        public static int UpgradeValue(int paid)=>checked(paid*3/4);
        public static int Score(Wallet wallet,int purchased,int upgradeValue,int fame)=>checked(wallet.Cash+purchased+upgradeValue+fame*50-wallet.Debt);
        public static IReadOnlyList<ScoreEntry> Rank(IEnumerable<ScoreEntry> source)
        {
            ScoreEntry[] sorted=source.OrderByDescending(s=>s.Score).ThenByDescending(s=>s.Fame).ThenByDescending(s=>s.Cash).ThenBy(s=>s.Seat).ToArray();
            int rank=0;
            return Array.AsReadOnly(sorted.Select((s,i)=>
            {
                if(i==0||s.Score!=sorted[i-1].Score||s.Fame!=sorted[i-1].Fame||s.Cash!=sorted[i-1].Cash)rank=i+1;
                return new ScoreEntry(s.Seat,s.Score,s.Fame,s.Cash,rank);
            }).ToArray());
        }
    }
}
