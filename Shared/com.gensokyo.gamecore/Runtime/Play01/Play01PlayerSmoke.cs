// SPDX-License-Identifier: CC0-1.0
// Isolated verification component, compiled only into explicitly marked internal builds.
#if GP_PLAY01_BUILD_PROOF
using System;
using System.IO;
using System.Linq;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GP.Play01
{
    internal sealed class Play01PlayerSmoke : MonoBehaviour
    {
        [Serializable] private sealed class Report
        {
            public string status="RUNNING",failure="",state="",output="";
            public int turns,inputs,purchases,upgrades,rentsObserved,routeChoices,frames,skills;
            public bool selected,restarted;
            public int width,height;
            public string gpu;
            public float elapsed,fps,pawnPixels;
        }
        private Play01Game game;
        private readonly Report report=new Report();
        private string output;
        private int stage,firstFrame;
        private float started,due;
        private bool purchaseCapture,routeCapture,upgradeCapture,skillCapture,skillImpact;
        private bool finished, paper, movementCapture, spedUp;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            bool requested=Environment.GetCommandLineArgs().Contains("-gp-play01-smoke");
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var intent=activity.Call<AndroidJavaObject>("getIntent"))requested|=intent.Call<string>("getStringExtra","gp_smoke")=="1";
#endif
            if(requested)new GameObject("Internal Play01 Smoke").AddComponent<Play01PlayerSmoke>();
        }
        private void Start()
        {
            output=Application.platform==RuntimePlatform.Android?Path.Combine(Application.temporaryCachePath,"Play01Smoke"):Path.GetFullPath(Path.Combine(Application.dataPath,"..","SmokeEvidence"));
            Directory.CreateDirectory(output);report.output=output;started=Time.realtimeSinceStartup;firstFrame=Time.frameCount;
        }
        private void Update()
        {
            if(finished||Time.realtimeSinceStartup<due)return;
            try
            {
                if(Time.realtimeSinceStartup-started>180)throw new InvalidOperationException("Real player did not finish within the bounded smoke window.");
                if(stage==0)
                {
                    game=FindFirstObjectByType<Play01Game>();if(game==null)return;
                    paper=game.transform.Find("Paper Craft District")!=null;Require(game.OnMenu,"clear entry menu");Capture("01-menu");stage=1;due=Time.realtimeSinceStartup+.25f;return;
                }
                if(stage==1)
                {
                    Click("Choose youmu");report.selected=game.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Selected Name").text==Play01Text.T("character.youmu");
                    Require(report.selected,"character selection");Click("Start");Require(!game.OnMenu&&game.Match!=null,"actual start button");
                    game.StartMatch(Enumerable.Range(0,32).Select(i=>(byte)(i+18)).ToArray());
                    if(paper){stage=10;due=Time.realtimeSinceStartup+.45f;return;}
                    Click("Speed");stage=2;due=Time.realtimeSinceStartup+.1f;return;
                }
                if(stage==10)
                {
                    var pawn=game.transform.Find("Seat Token "+game.Match.ActiveSeat).GetComponentInChildren<SpriteRenderer>();
                    var camera=Camera.main;
                    var bottom=camera.WorldToScreenPoint(pawn.transform.position);
                    var top=camera.WorldToScreenPoint(pawn.transform.TransformPoint(new Vector3(0,pawn.sprite.bounds.size.y,0)));
                    report.pawnPixels=top.y-bottom.y;
                    float normalized=report.pawnPixels*1080/Screen.height;
                    Require(normalized>=110&&normalized<=180,"readable pawn scale: "+normalized);
                    Require(!game.GetComponentsInChildren<Image>(false).Any(i=>i.name=="Action Panel"),"roll view has no persistent right panel");
                    Capture("01a-follow");stage=14;due=Time.realtimeSinceStartup+.11f;return;
                }
                if(stage==11)
                {
                    Capture("01b-overview");stage=15;due=Time.realtimeSinceStartup+.11f;return;
                }
                if(stage==14)
                {
                    Click("Overview");stage=11;due=Time.realtimeSinceStartup+.8f;return;
                }
                if(stage==15)
                {
                    Click("Follow");stage=12;due=Time.realtimeSinceStartup+.75f;return;
                }
                if(stage==12)
                {
                    Click("Roll");stage=2;due=Time.realtimeSinceStartup+.06f;return;
                }
                if(stage==2)
                {
                    var match=game.Match;
                    if(paper&&game.IsAnimating&&!movementCapture)
                    {
                        movementCapture=true;Capture("01c-movement");return;
                    }
                    if(paper&&movementCapture&&!spedUp&&!game.IsAnimating)
                    {
                        spedUp=true;Click("Speed");
                    }
                    if(skillImpact){skillImpact=false;Capture("05b-skill-impact");}
                    if(!skillCapture&&match.Phase==MatchPhase.RentDefense&&match.ActiveSeat==match.HumanSeat&&!game.IsAnimating)
                    {skillCapture=true;Capture("05a-skill-defense");due=Time.realtimeSinceStartup+.2f;return;}
                    if(!purchaseCapture&&match.Phase==MatchPhase.Purchase&&match.ActiveSeat==match.HumanSeat&&!game.IsAnimating)
                    {purchaseCapture=true;Capture("02-purchase");due=Time.realtimeSinceStartup+.2f;return;}
                    if(!routeCapture&&match.Phase==MatchPhase.Route&&match.ActiveSeat==match.HumanSeat&&!game.IsAnimating)
                    {routeCapture=true;Capture("03-route");due=Time.realtimeSinceStartup+.2f;return;}
                    if(!upgradeCapture&&match.Phase==MatchPhase.Upgrade&&(!paper||match.ActiveSeat==match.HumanSeat&&!game.IsAnimating))
                    {upgradeCapture=true;Capture("04-upgrade");due=Time.realtimeSinceStartup+.1f;return;}
                    string journal=game.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Journal").text;
                    if(report.rentsObserved==0&&journal.Contains("支付通行费")){report.rentsObserved=1;Capture("05-rent");}
                    if(match.Phase==MatchPhase.Result)
                    {
                        report.turns=match.CompletedTurns;report.inputs=match.Inputs.Count;
                        report.purchases=match.Inputs.Count(i=>!i.Timeout&&i.Action==MatchAction.Purchase);
                        report.upgrades=match.Inputs.Count(i=>!i.Timeout&&i.Action==MatchAction.Upgrade);
                        report.routeChoices=match.Inputs.Count(i=>!i.Timeout&&i.Action==MatchAction.Route);
                        report.skills=match.Inputs.Count(i=>!i.Timeout&&i.Action==MatchAction.UseSkill);
                        report.state=match.StateKey();report.frames=Time.frameCount-firstFrame;
                        Require(report.turns==20&&match.Rankings().Count==4,"five-round result");
                        Require(report.purchases>0&&report.upgrades>0&&report.rentsObserved>0&&report.routeChoices>0,"purchase/rent/upgrade/route exercised");
                        Require(report.skills>0,"Youmu skill exercised through actual UI");
                        Require(report.frames>20,"player loop advanced");
                        report.width=Screen.width;report.height=Screen.height;report.gpu=SystemInfo.graphicsDeviceName;
                        report.elapsed=Time.realtimeSinceStartup-started;report.fps=report.frames/report.elapsed;
                        Capture("06-result");stage=3;due=Time.realtimeSinceStartup+.3f;return;
                    }
                    if(match.ActiveSeat==match.HumanSeat&&!game.IsAnimating)
                    {
                        MatchChoice choice=match.ChooseAiAction();
                        string button=choice.Action==MatchAction.UseSkill?"UseSkill":choice.Action==MatchAction.Roll?"Roll":choice.Action==MatchAction.Route?choice.EdgeId:choice.Action==MatchAction.Purchase?"Purchase":choice.Action==MatchAction.Upgrade?"Upgrade":"Pass";
                        if(paper&&!game.GetComponentsInChildren<Button>(false).Any(b=>b.name==button&&b.interactable))
                            return; // LateUpdate exposes the newly legal control after movement or a seat transition.
                        Click(button);skillImpact|=choice.Action==MatchAction.UseSkill;due=Time.realtimeSinceStartup+.06f;
                    }
                    return;
                }
                if(stage==3)
                {
                    Click("Restart");var match=game.Match;
                    report.restarted=match.CompletedTurns==0&&match.Properties.All(p=>p.OwnerSeat<0)&&match.Seats.All(s=>s.Node=="00")&&match.Seats.Sum(s=>s.Wallet.Cash)==4100;
                    Require(report.restarted,"actual restart resets holdings and resources");stage=paper?13:4;if(!paper)Capture("07-restart");due=Time.realtimeSinceStartup+.30f;return;
                }
                if(stage==13){Capture("07-restart");stage=4;due=Time.realtimeSinceStartup+.25f;return;}
                Finish(null);
            }
            catch(Exception error){Finish(error.ToString());}
        }
        private void Click(string name)
        {
            var button=game.GetComponentsInChildren<Button>(false).Single(b=>b.name==name);
            Require(button.interactable,"button enabled: "+name);button.onClick.Invoke();
        }
        private void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.Combine(output,name+".png"));
        private static void Require(bool value,string name){if(!value)throw new InvalidOperationException(name);}
        private void Finish(string failure)
        {
            finished=true;report.status=failure==null?"PASS":"FAIL";report.failure=failure??"";
            string json=JsonUtility.ToJson(report,true);File.WriteAllText(Path.Combine(output,"report.json"),json);
            Debug.Log("[GP-PLAY01-SMOKE] "+JsonUtility.ToJson(report));
            Application.Quit(failure==null?0:2);
        }
    }
}
#endif
