// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Domain;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GP.Play01.Play01Text;

namespace GP.Play01
{
    public sealed partial class Play01Game
    {
        private readonly Dictionary<string,Sprite> paperSkins=new Dictionary<string,Sprite>();
        private TMP_Text journey, resources;
        private RectTransform actionPanel;
        private bool inspecting;
        private long viewedRevision=-1;
        private static readonly Color Cream=new Color32(255,237,197,255);
        private static readonly Color GoldInk=new Color32(247,205,127,255);

        private Sprite PaperSkin(string name)
        {
            if(paperSkins.TryGetValue(name,out var sprite))return sprite;
            var texture=Resources.Load<Texture2D>("Paper11/"+name);
            sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),
                100,0,SpriteMeshType.FullRect,new Vector4(18,18,18,18));
            paperSkins.Add(name,sprite);
            return sprite;
        }

        private void Skin(Image image,string name)
        {
            image.sprite=PaperSkin(name);
            image.type=Image.Type.Sliced;
            image.color=Color.white;
        }

        private void MoveUi(Component component,float x,float y,float w,float h)
        {
            var rect=(RectTransform)component.transform;
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(w,h);
        }

        private void SetButtonSkin(Button button,bool primary)
        {
            Skin(button.GetComponent<Image>(),primary?"Crimson":"Indigo");
            var caption=button.GetComponentInChildren<TMP_Text>(true);
            caption.color=Cream;
            caption.fontStyle=FontStyles.Bold;
            caption.fontSize=26;
            var colors=button.colors;
            colors.highlightedColor=new Color(1,.94f,.83f);
            colors.pressedColor=new Color(.72f,.68f,.60f);
            colors.selectedColor=Color.white;
            colors.disabledColor=new Color(.60f,.62f,.62f,.82f);
            button.colors=colors;
        }

        private void BuildPaperUi()
        {
            foreach(string item in new[]{"Title","Map Note","Map Legend","Journal Backing","Journal","Leader","Status"})
                frame.Find(item).gameObject.SetActive(false);

            var headerBacking=frame.Find("Header Backing").GetComponent<Image>();
            Skin(headerBacking,"Indigo");
            MoveUi(headerBacking,1248,962,640,88);
            MoveUi(header,1274,974,484,58);
            header.color=Cream;
            header.fontSize=27;
            header.alignment=TextAlignmentOptions.MidlineLeft;
            MoveUi(timer,1764,974,94,58);
            timer.color=GoldInk;
            timer.fontSize=23;
            timer.alignment=TextAlignmentOptions.MidlineRight;

            for(int i=0;i<4;i++)
            {
                var card=seatPanels[i];
                Skin(card,"Indigo");
                MoveUi(card,30+i*298,962,285,88);
                MoveUi(seatImages[i],16,10,54,67);
                MoveUi(seatTexts[i],84,4,191,80);
                seatTexts[i].alignment=TextAlignmentOptions.MidlineLeft;
                seatTexts[i].color=Cream;
                seatTexts[i].fontSize=22;
            }

            var left=Panel(frame,"Traveler ledger",30,29,398,91,Color.white);
            Skin(left,"Indigo");
            resources=Text(left.transform,"Current resources","",22,8,352,75,24,TextAlignmentOptions.MidlineLeft);
            resources.color=Cream;
            var controls=new[]{
                speedButton,soundButton,
                MakeButton(frame,"Overview","全图",0,0,124,55,()=>SetMap02Overview(true)),
                MakeButton(frame,"Follow","跟随",0,0,124,55,()=>SetMap02Overview(false))
            };
            for(int i=0;i<controls.Length;i++)
            {
                MoveUi(controls[i],461+i*185,39,173,64);
                var label=controls[i].GetComponentInChildren<TMP_Text>();
                MoveUi(label,3,4,167,56);
                SetButtonSkin(controls[i],false);
            }

            var right=frame.Find("Action Panel").GetComponent<Image>();
            actionPanel=right.rectTransform;
            Skin(right,"Indigo");
            MoveUi(right,1442,135,446,366);
            portrait.gameObject.SetActive(false);
            MoveUi(details,28,151,390,196);
            details.color=Cream;
            details.fontSize=25;
            details.enableAutoSizing=true;
            details.fontSizeMin=21;
            details.fontSizeMax=25;
            actions.SetParent(frame,false);
            MoveUi(actions,1464,162,402,123);

            dice.rectTransform.SetParent(frame,false);
            MoveUi(dice,1500,39,70,70);
            journey=Text(frame,"Focus location","",697,130,530,49,27,TextAlignmentOptions.Center);
            journey.color=Cream;
            var shadow=journey.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(.07f,.12f,.10f,.98f);
            shadow.effectDistance=new Vector2(2,-2);
            feedback=Text(frame,"Action feedback","",676,865,540,66,33,TextAlignmentOptions.Center);
            feedback.color=GoldInk;
            var feedbackShadow=feedback.gameObject.AddComponent<Shadow>();
            feedbackShadow.effectColor=new Color(.08f,.14f,.13f,.95f);
            feedbackShadow.effectDistance=new Vector2(2,-2);

            for(int n=0;n<24;n++)
            {
                var badge=badgeColors[n];
                badge.color=Color.clear;
                MoveUi(badge,0,0,75,60);
                MoveUi(badgeTexts[n],0,0,75,60);
                badgeTexts[n].fontSize=24;
                badgeTexts[n].fontStyle=FontStyles.Bold;
                badgeTexts[n].color=new Color32(82,61,43,255);
                ownerStamps[n]=Text(badge.transform,"Ownership seal","",52,31,48,28,19,TextAlignmentOptions.Center);
                ownerStamps[n].fontStyle=FontStyles.Bold;
                ownerStamps[n].color=Cream;
                var stampShadow=ownerStamps[n].gameObject.AddComponent<Shadow>();
                stampShadow.effectColor=new Color(.10f,.13f,.12f,1);
                stampShadow.effectDistance=new Vector2(2,-2);
            }

            var veil=menu.GetComponent<Image>();
            veil.color=new Color(.08f,.16f,.19f,.28f);
            var menuSurface=menu.transform.Find("Surface").GetComponent<Image>();
            Skin(menuSurface,"Indigo");
            MoveUi(menuSurface,32,118,1360,842);
            var s=menuSurface.transform;
            MoveUi(s.Find("Title"),48,706,792,94);
            MoveUi(s.Find("Local"),52,637,840,49);
            MoveUi(s.Find("Choose"),52,573,860,43);
            MoveUi(s.Find("How"),52,62,827,67);
            MoveUi(s.Find("Scope"),52,27,850,28);
            s.Find("Subtitle").gameObject.SetActive(false);
            s.Find("Scope").GetComponent<TMP_Text>().text="非官方东方二次创作";
            s.Find("Local").GetComponent<TMP_Text>().text="本地巡游 · 1 人与 3 位旅伴 · 五轮";
            foreach(var label in s.GetComponentsInChildren<TMP_Text>())label.color=Cream;
            for(int i=0;i<8;i++)
            {
                var choice=s.Find("Choose "+Play01Art.CharacterIds[i]).GetComponent<Button>();
                MoveUi(choice,52+i%4*211,357-i/4*202,194,183);
                SetButtonSkin(choice,false);
                MoveUi(choice.transform.Find("Name"),0,8,194,35);
                MoveUi(choice.transform.Find("Chibi"),35,45,124,132);
            }
            MoveUi(selectionPortrait,911,191,383,522);
            MoveUi(selectedName,893,144,422,54);
            selectedAbility=Text(s,"Ability","",883,102,435,40,21,TextAlignmentOptions.Center);
            selectedAbility.color=GoldInk;
            var start=s.Find("Start").GetComponent<Button>();
            MoveUi(start,913,28,381,66);
            MoveUi(start.transform.Find("Caption"),8,5,365,55);
            SetButtonSkin(start,true);
            Skin(resultPanel.GetComponent<Image>(),"Indigo");
            foreach(var label in resultPanel.GetComponentsInChildren<TMP_Text>(true))label.color=Cream;
            foreach(var button in resultPanel.GetComponentsInChildren<Button>(true))SetButtonSkin(button,button.name=="Restart");
        }

        private void RefreshPaperSeat(int i)
        {
            var seat=Match.Seats[i];
            Skin(seatPanels[i],i==Match.ActiveSeat?"Crimson":"Indigo");
            seatImages[i].sprite=art.Portraits[characters[i]];
            seatTexts[i].text=(char)('A'+i)+" · "+Name(i)+$"\n<size=29><color=#F7CD7F><b>{seat.Wallet.Cash}</b></color></size>";
        }

        private void RefreshPaperDetails()
        {
            var seat=Match.Seats[Match.ActiveSeat];
            if(DecisionPhase(Match.Phase)&&Match.ActiveSeat==Match.HumanSeat)
            {
                if(Match.Phase==MatchPhase.RentDefense)
                {
                    details.text=$"<size=31><b>二刀流</b></size>\n消耗 2 灵力 · 冷却 1 回合\n通行费  <color=#F7CD7F>{Match.PendingRent} → {Match.DefendedRent}</color>\n节省 {Match.PendingRent-Match.DefendedRent} · 支付后 {Math.Max(0,seat.Wallet.Cash-Match.DefendedRent)}";
                    return;
                }
                if(Match.Phase==MatchPhase.Route)
                {
                    details.text=$"<size=31><b>岔路选择</b></size>\n{T("node."+seat.Node)}\n每条路线前进一步";
                    return;
                }
            }
            string id=selectedNode.ToString("00");
            var property=Match.Properties.SingleOrDefault(p=>p.Definition.Node==id);
            string text=$"<size=31><b>{T("node."+id)}</b></size>";
            if(property==null)
            {
                details.text=text+"\n"+(id=="00"?T("income"):"巡游地点");
                return;
            }
            if(Match.Phase==MatchPhase.Purchase)
                text+=$"\n经营权  <color=#F7CD7F>{property.Definition.Price}</color>\n基础通行费  {property.Definition.Rent}";
            else if(property.OwnerSeat>=0)
            {
                text+=$"\n{Name(property.OwnerSeat)} · {property.Level} 级\n通行费  {Match.RentAt(property)}";
                if(Match.Phase==MatchPhase.Upgrade&&property.Level<3)
                {
                    bool monopoly=Match.Properties.Where(p=>p.Definition.Region==property.Definition.Region).All(p=>p.OwnerSeat==property.OwnerSeat);
                    text+=$" → {Economy.Rent(property.Definition.Rent,property.Level+1,monopoly)}";
                }
            }
            else text+=$"\n待经营 · {property.Definition.Price} 币\n基础通行费  {property.Definition.Rent}";
            if(Match.Phase==MatchPhase.Purchase||Match.Phase==MatchPhase.Upgrade)
                text+=Match.CanTrade?$"\n现金  <color=#F7CD7F>{seat.Wallet.Cash} → {seat.Wallet.Cash-Match.OfferPrice}</color>":"\n<size=21>"+T("cannot")+"</size>";
            details.text=text;
        }

        private void PaperActionButton(string id,string text,int index,UnityEngine.Events.UnityAction click)
        {
            bool roll=Match.Phase==MatchPhase.Roll;
            if(roll)text="掷骰子";
            if(id=="Purchase")text="购入 · "+Match.OfferPrice;
            if(id=="Upgrade")text="升级 · "+Match.OfferPrice;
            float width=roll?302:402;
            var button=MakeButton(actions,id,text,0,roll?0:68-index*66,width,roll?79:58,click);
            button.gameObject.SetActive(false);
            SetButtonSkin(button,index==0&&Match.Phase!=MatchPhase.Route||Match.Phase==MatchPhase.Route&&board.Edges.Any(edge=>edge.Id==id&&edge.Kind==EdgeKind.Shortcut));
            actionButtons.Add(button);
        }

        private static bool DecisionPhase(MatchPhase phase)=>
            phase==MatchPhase.Purchase||phase==MatchPhase.Upgrade||phase==MatchPhase.Route||phase==MatchPhase.RentDefense;

        private void UpdatePaperUi()
        {
            bool running=!OnMenu&&Match!=null&&Match.Phase!=MatchPhase.Result;
            bool human=running&&Match.ActiveSeat==Match.HumanSeat;
            bool decision=human&&!IsAnimating&&DecisionPhase(Match.Phase);
            if(Match==null||viewedRevision!=Match.Revision)
            {
                inspecting=false;
                viewedRevision=Match==null?-1:Match.Revision;
            }
            actionPanel.gameObject.SetActive(running&&(decision||inspecting&&!IsAnimating));
            actions.gameObject.SetActive(human&&!IsAnimating);
            if(human)
            {
                bool roll=Match.Phase==MatchPhase.Roll;
                MoveUi(actions,roll?1586:1464,roll?35:153,roll?302:402,128);
                foreach(var button in actionButtons)button.gameObject.SetActive(!IsAnimating);
            }
            foreach(string name in new[]{"Header Backing","Round","Timer","Traveler ledger","Speed","Sound","Overview","Follow"})
                frame.Find(name).gameObject.SetActive(running);
            foreach(var card in seatPanels)card.gameObject.SetActive(running);
            dice.gameObject.SetActive(running&&diceShown&&!mapOverview);
            journey.gameObject.SetActive(running&&!mapOverview&&!IsAnimating);
            labelLayer.gameObject.SetActive(running);
            if(!running)return;

            var seat=Match.Seats[Match.HumanSeat];
            resources.text=$"<b>{Name(Match.HumanSeat)}</b>  ·  {seat.Wallet.Cash} 币\n<size=20>灵力 {seat.Power}   名望 {seat.Fame}"+(seat.Wallet.Debt>0?$"   欠款 {seat.Wallet.Debt}":"")+"</size>";
            journey.text=T("node."+Match.Seats[Match.ActiveSeat].Node);
            foreach(var edge in board.Edges)
            {
                bool shortcut=edge.Kind==EdgeKind.Shortcut;
                bool legal=decision&&Match.Phase==MatchPhase.Route&&Match.Routes.Contains(edge.Id);
                paperRoutes[edge.Id].sharedMaterial=legal?(shortcut?paperShortcutActive:paperRouteActive):(shortcut?paperShortcut:paperTrail);
            }
            UpdatePaperLabels();
        }

        private void UpdatePaperLabels()
        {
            var direction=cameraRig.transform.forward;
            direction.y=0;
            direction.Normalize();
            for(int i=0;i<24;i++)
            {
                string id=i.ToString("00");
                var point=Point(id);
                Vector3 screen=cameraRig.WorldToViewportPoint(point);
                bool visible=screen.x>.02f&&screen.x<.98f&&screen.y>.10f&&screen.y<.89f;
                badges[i].gameObject.SetActive(visible);
                if(!visible)continue;
                PlaceLabel(badges[i],point-direction*.69f+Vector3.up*.102f);
                bool occupied=Match.Seats.Any(s=>s.Node==id);
                badgeTexts[i].text=i==0?"起":definitions.Any(d=>d.Node==id)?"店":i==3||i==9||i==15?"岔":i==6?"泉":"游";
                bool occluded=PaperLandmarkInFront(point);
                bool showMark=!mapOverview&&!occupied&&!occluded;
                badgeTexts[i].gameObject.SetActive(showMark);
                ownerStamps[i].gameObject.SetActive(showMark&&ownership[i].gameObject.activeSelf);
                badgeColors[i].raycastTarget=!occluded;
            }
        }

        private void InspectPaperNode(int node)
        {
            if(Match==null||OnMenu||IsAnimating||Match.Phase==MatchPhase.Result||
                DecisionPhase(Match.Phase)&&Match.ActiveSeat==Match.HumanSeat)return;
            inspecting=!inspecting||selectedNode!=node;
            selectedNode=node;
            RefreshPaperDetails();
            PlaySound("click");
        }
    }
}
