// SPDX-License-Identifier: CC0-1.0
using System;
using GP.Session;
using UnityEngine;
using UnityEngine.UI;

namespace GensokyoParty.Quick36
{
    public sealed partial class Quick36Game
    {
        enum MenuPage { Title, Seats, Guide }
        MenuPage menuPage, guideReturn;
        int roundLimit=5;
        readonly bool[] humans={true,true,true,true};
        AudioSource ambience;
        AudioClip stream,canopy,finale;
        bool victoryPlayed;
        internal int? ProofSeed { private get; set; }

        void UpdateAmbience()
        {
            string region=BoardNodes[Match.Seats[Match.ActiveSeat].Node].Region;
            var clip=region=="bamboo-forest"||region=="magic-forest"?canopy:
                region=="youkai-mountain"||region=="misty-lake"||region=="human-village"?stream:null;
            if(clip==ambience.clip && (!clip || ambience.isPlaying))return;
            ambience.Stop();ambience.clip=clip;if(clip)ambience.Play();
        }
        void SelectPage(MenuPage page)
        {
            menuPage=page;setupDeadline=Now+45000;Render();
        }
        void Guide()
        {
            guideReturn=menuPage;SelectPage(MenuPage.Guide);
        }
        void Menu()
        {
            if(menuPage==MenuPage.Seats){SeatMenu();return;}
            if(menuPage==MenuPage.Guide){
                var g=Paper(sheet,"Ivory",145,95,1310,710).transform;
                Text(g,"第一次来幻想乡？",48,26,980,79,48,Ink,true);
                string[] titles={"掷骰与选路","买店与扩建","经过与停留","符卡与异变"};
                string[] notes={"轮到你时按空格掷骰。遇到岔路，比较两条路的预计落点。","停在无主商铺可买下。自己回合掷骰前，可花钱扩建推荐的店铺。","经过对手商铺，每回合最多付一次过店费。停在对手店铺另付租金。","左下查看手牌，时机合适时点右侧行动。第二轮在红魔馆或调查格调查红雾，可获名望。"};
                int[] ids={1,14,0,13};
                for(int i=0;i<4;i++){
                    int x=49+i%2*620,y=131+i/2*176;
                    Mark(g,Marks[ids[i]],x,y+9,64);
                    Text(g,titles[i],x+84,y,491,46,29,Plum,true);
                    Text(g,notes[i],x+84,y+46,487,98,24,Ink);
                }
                Text(g,"最后按总资产排名：现金、地产和名望都计分。",52,501,1180,56,27,Ink,true);
                Button(g,"知道了",887,592,368,77,()=>SelectPage(guideReturn),true,26);
                return;
            }
            var panel=Paper(sheet,"Indigo",69,88,604,716).transform;
            var title=Text(panel,"东方幻想巡游",24,26,556,118,70,Cream,true,true);
            title.font=FestivalPrint.Brush(Art.Font);title.enableAutoSizing=false;title.fontSize=94;
            Text(panel,"幻 想 乡   ·   展 会 棋 盘",33,144,538,58,26,Gold,false,true);
            Button(panel,"快速开始  ·  四人五轮",49,243,506,83,()=>{
                SelectMap(false);roundLimit=5;for(int i=0;i<4;i++)humans[i]=true;BeginConfigured();
            },true,31);
            Button(panel,"配置巡游",49,344,506,77,()=>SelectMap(false),false,29);
            Button(panel,"幻想乡大巡游 · 72 格",49,429,506,81,()=>SelectMap(true),false,29);
            Button(panel,"初次游玩",312,534,242,70,Guide,false,25);
            Button(panel,"经典 24 格",49,534,240,70,()=>OnExit?.Invoke(),false,25);
            Button(sheet,"舞台大富翁 · 手机入场",730,515,520,72,OpenStage,true,29);
            Button(sheet,"幻想乡图鉴",730,610,365,72,OpenAtlas,false,24);
            if(PlayerPrefs.HasKey(SaveSlot))
                Button(sheet,"继续上次大巡游",730,700,365,73,ResumeTour,true,24);
            Button(panel,muted?"声音 关":"声音 开",56,636,220,51,()=>{muted=!muted;music.mute=sound.mute=ambience.mute=muted;Render();},false,19);
            Button(panel,fast?"快速演出":"常速演出",322,636,220,51,()=>{Fast=!Fast;Render();},false,19);
        }
        void SeatMenu()
        {
            var p=Paper(sheet,"Ivory",46,145,1508,650).transform;
            Text(p,grandTour?"幻想乡大巡游":"配置巡游",35,23,280,69,43,Ink,true);
            int[] rounds=grandTour?new[]{12,16,20}:new[]{5,8,10};
            for(int i=0;i<rounds.Length;i++){
                int value=rounds[i];string name=grandTour?value+" 轮":value==5?"5 轮 · 极速":value==8?"8 轮 · 标准":"10 轮 · 长局";
                Button(p,name,342+i*238,32,220,62,()=>{roundLimit=value;SelectPage(MenuPage.Seats);},roundLimit==value,24);
            }
            Button(p,"返回主菜单",1240,32,226,59,()=>SelectPage(MenuPage.Title),false,20);
            for(int i=0;i<4;i++){
                int seat=i,hero=picks[i];var c=Paper(p,"Indigo",32+i*364,127,349,325).transform;
                Text(c,((char)('A'+i))+" 席",15,15,90,48,24,Gold,true);
                Button(c,((char)(65+i))+" · "+(humans[i]?"玩家":"电脑"),199,14,135,49,()=>{humans[seat]=!humans[seat];SelectPage(MenuPage.Seats);},humans[i],20);
                CutOut(c,Art.Portraits[ArtIds[hero]],13,67,156,235);
                Text(c,Names[hero],174,81,167,53,27,Cream,true);
                Text(c,Skills[hero],174,144,166,38,20,Gold,true);
                Text(c,Ability[hero],174,183,160,71,19,Cream);
                Button(c,"换角色",172,256,155,49,()=>{
                    int other=Array.IndexOf(picks,(picks[seat]+1)%4);
                    picks[other]=picks[seat];picks[seat]=(picks[seat]+1)%4;
                    SelectPage(MenuPage.Seats);
                },false,19);
            }
            Text(p,grandTour?"地表 72 格 · B53 前往旧地狱，B83 前往冥界。岔路可选择沿途地点。":"点击席位可切换玩家与电脑。每人每轮都有一次行动。",33,472,1120,55,24,Ink);
            Button(p,"玩法说明",35,553,217,67,Guide,false,23);
            timer=Text(p,"",760,552,300,65,20,Plum,false,true);
            Button(p,"开始巡游",1091,536,380,87,()=>BeginConfigured(),true,31);
        }
    }
}
