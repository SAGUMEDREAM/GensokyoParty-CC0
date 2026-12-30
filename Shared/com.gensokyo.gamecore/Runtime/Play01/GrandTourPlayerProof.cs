// SPDX-License-Identifier: CC0-1.0
#if GP_QUICK36 && GP_PLAY01_BUILD_PROOF
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GP.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GensokyoParty.Quick36
{
    internal sealed class GrandTourPlayerProof : MonoBehaviour
    {
        Quick36Game game;
        string output;
        readonly HashSet<string> photos = new HashSet<string>();
        readonly List<string> actions = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetCommandLineArgs().Contains("-gp-tour-proof"))
                new GameObject("Grand Tour native QA").AddComponent<GrandTourPlayerProof>();
        }
        static string Arg(string key, string fallback)
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,key);
            return i>=0 && i+1<args.Length ? args[i+1] : fallback;
        }
        IEnumerator Snap(string id)
        {
            if(!photos.Add(id)) yield break;
            yield return new WaitForEndOfFrame();
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output,id+".png"),frame.EncodeToPNG());
            Destroy(frame);
        }
        void Fail(string reason)
        {
            File.WriteAllText(Path.Combine(output,"failed.txt"),reason);
            Application.Quit(1);
        }

        public static string Choose(QuickMatch match)
        {
            return match.AiChoice();
        }

        Button FindControl(string label) => game.GetComponentsInChildren<Button>()
            .FirstOrDefault(view=>view.isActiveAndEnabled && view.GetComponentInChildren<TMP_Text>()?.text==label);

        IEnumerator Start()
        {
            output=Path.GetFullPath(Arg("-gp-output",Path.Combine(Application.temporaryCachePath,"TourQA")));
            Directory.CreateDirectory(output);
            float start=Time.realtimeSinceStartup;
            while(!(game=FindFirstObjectByType<Quick36Game>()) && Time.realtimeSinceStartup-start<15) yield return null;
            if(!game){Fail("Missing map menu");yield break;}
            yield return new WaitForSecondsRealtime(.7f);
            yield return Snap("00-menu");
            int seed=int.Parse(Arg("-gp-seed","42")), rounds=int.Parse(Arg("-gp-rounds","12"));
            game.StartTourProof(seed,rounds);
            game.Fast=true;
            var match=game.Match;
            if(match==null || !match.GrandTour || match.Board.Length!=96){Fail("Incorrect map");yield break;}
            yield return new WaitForSecondsRealtime(.7f);
            yield return Snap("01-follow");
            game.SetOverview(true);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Snap("02-overview");
            foreach(var site in new[]{("M07",0,-32),("M08",8,-32),("M10",25,-48),("M12",18,-17),("M26",40,30),("B51",18,13),("M25",39,23),("M46",-40,-15),("temple",-36,14),("bamboo",-33,24),("sanctum",4,41),("manor",69,16),("dye-yard",-6,-10),("mushroom",33,-34),("aqueduct",49,25)})
            {
                game.World.InspectRegion(new Vector3(site.Item2,1,site.Item3),8f);
                yield return new WaitForSecondsRealtime(.25f);
                yield return Snap("district-"+site.Item1);
            }
            game.SetOverview(false);
            int enters=0,returns=0; bool resumedNether=false;
            while(!match.Finished)
            {
                if(Time.realtimeSinceStartup-start>480){Fail("Timed out at turn "+match.Turn);yield break;}
                if(game.Stage=="moving"){yield return null;continue;}
                var node=match.Board[match.Seats[match.ActiveSeat].Node];
                yield return Snap("phase-"+match.Phase);
                if(match.IncidentActive)yield return Snap("incident-"+(uint)seed%3);
                if(node.Id.StartsWith("U",StringComparison.Ordinal))yield return Snap("underground-follow");
                if((node.Id.StartsWith("U",StringComparison.Ordinal)||node.Id.StartsWith("N",StringComparison.Ordinal)) && !photos.Contains("world-"+node.Id[0])){
                    game.SetOverview(true);
                    yield return new WaitForSecondsRealtime(.85f);
                    yield return Snap("world-"+node.Id[0]);
                    bool nether=node.Id[0]=='N';
                    var landmark=nether?"西行妖":"灼热工坊";
                    var landmarkButton=FindControl(landmark);
                    if(!landmarkButton){Fail("Missing world landmark "+landmark);yield break;}
                    {
                        landmarkButton.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.35f);
                        yield return Snap("landmark-"+node.Id[0]);
                    }
                    game.SetOverview(false);
                    yield return new WaitForSecondsRealtime(.5f);
                    yield return Snap("follow-"+node.Id[0]);
                }
                if(match.Phase=="commission" && (node.Id.StartsWith("N")||node.Id.StartsWith("U")))
                    yield return Snap("commission-"+node.Id);
                if(!resumedNether && node.Id[0]=='N'){
                    int previousTurn=match.Turn, previousSeat=match.ActiveSeat;
                    string previousPhase=match.Phase;
                    game.SetOverview(true);
                    var save=FindControl("保存并返回主菜单");
                    if(!save){Fail("Missing save control in Netherworld");yield break;}
                    save.onClick.Invoke();yield return null;
                    var resume=FindControl("继续上次大巡游");
                    if(!resume){Fail("Missing resume control");yield break;}
                    resume.onClick.Invoke();yield return null;
                    match=game.Match;
                    if(match==null || match.Turn!=previousTurn || match.ActiveSeat!=previousSeat ||
                        match.Phase!=previousPhase || match.Board[match.Seats[previousSeat].Node].Id!=node.Id){
                        Fail("Netherworld resume diverged");yield break;
                    }
                    resumedNether=true;
                    yield return Snap("resumed-N");
                }
                string id=Choose(match);
                int seat=match.ActiveSeat;
                int turn=match.Turn;
                string phase=match.Phase;
                if(id=="enter"||id=="return")yield return Snap("offer-"+id+"-"+node.Id);
                if(!game.Submit(id)){Fail("Illegal action "+id+" at "+node.Id+" phase="+phase);yield break;}
                actions.Add(turn+"\t"+seat+"\t"+node.Id+"\t"+phase+"\t"+id+"\t"+match.Message.Replace('\n',' '));
                if(id=="enter")enters++;
                if(id=="return")returns++;
                yield return null;
            }
            while(game.Stage!="result" && Time.realtimeSinceStartup-start<480)yield return null;
            if(game.Stage!="result"||match.Turn!=rounds*4){Fail("Missing result");yield break;}
            yield return new WaitForSecondsRealtime(.5f);
            yield return Snap("08-result");
            foreach(var label in new[]{"幻想乡图鉴","地点","角色","事件","异变","作品","合上图鉴"}){
                var button=FindControl(label);
                if(!button){Fail("Missing atlas control "+label);yield break;}
                button.onClick.Invoke();
                yield return null;
                if(label!="合上图鉴")yield return Snap("atlas-"+label);
            }
            var restart=game.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.GetComponentInChildren<TMP_Text>()?.text=="再来一局");
            if(!restart){Fail("Missing restart button");yield break;}
            restart.onClick.Invoke();
            yield return null;
            if(game.Match==null || !game.Match.GrandTour || game.Match.Turn!=0 || game.Match.RoundLimit!=rounds){Fail("Restart changed map or retained match");yield break;}
            yield return Snap("09-restart");
            File.WriteAllLines(Path.Combine(output,"actions.tsv"),actions);
            File.WriteAllText(Path.Combine(output,"run.txt"),$"PASS seed={seed} rounds={rounds} turns={match.Turn} actions={actions.Count} resumedNether={resumedNether} enters={enters} returns={returns} purchases={match.Purchases} rents={match.RentPayments} restart=true seconds={Time.realtimeSinceStartup-start:F2} gpu={SystemInfo.graphicsDeviceName}");
            PlayerPrefs.DeleteKey(Quick36Game.ProofSave); PlayerPrefs.DeleteKey(Quick36Game.ProofSeats); PlayerPrefs.Save();
            Application.Quit(0);
        }
    }
}
#endif

