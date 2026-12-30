// SPDX-License-Identifier: CC0-1.0
#if GP_QUICK36 && GP_PLAY01_BUILD_PROOF
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GP.Session;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GensokyoParty.Quick36
{
    // Internal Windows QA. Only runs when an explicit command-line argument is present.
    public sealed class Quick36PlayerProof : MonoBehaviour
    {
        string output;
        readonly HashSet<string> pictures = new HashSet<string>();
        Quick36Game game;
        float started;
        string mode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetCommandLineArgs().Contains("-gp-quick-proof"))
                new GameObject("THO native verification").AddComponent<Quick36PlayerProof>();
        }

        static string Arg(string key, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, key);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
        }

        IEnumerator Start()
        {
            mode = Arg("-gp-style", "shared");
            int seed = int.Parse(Arg("-gp-seed", "36"));
            output = Path.GetFullPath(Arg("-gp-output", Path.Combine(Application.dataPath, "..", "QuickEvidence", mode)));
            Directory.CreateDirectory(output);
            game = null;
            for (int i = 0; i < 300 && game == null; i++)
            {
                yield return null;
                game = FindFirstObjectByType<Quick36Game>();
            }
            if (game == null) { Fail("Quick36 menu missing."); yield break; }
            yield return new WaitForSecondsRealtime(.6f);
            yield return Snap("00-setup");
            if(mode=="gallery"){
                game.StartMatch(true,seed);game.SetOverview(true);
                foreach(var site in new[]{
                    ("shrine",new Vector3(5,1,7),11f),("village",new Vector3(24,1,2),15f),
                    ("lake",new Vector3(64,2,17),20f),("mountain",new Vector3(84,9,56),20f),
                    ("forest",new Vector3(45,1,-12),13f),("bamboo",new Vector3(50,2,61),11f),
                    ("temple",new Vector3(8,2,30),11f),("gate",new Vector3(28,2,68),12f)}){
                    game.World.InspectRegion(site.Item2,site.Item3);
                    yield return null;yield return Snap(site.Item1);
                }
                Application.Quit(0);yield break;
            }
            float setupStarted = Time.realtimeSinceStartup;
            int rounds=int.Parse(Arg("-gp-rounds","5"));
            game.ProofSeed=seed;
            if(!ClickLabel("初次游玩")){Fail("Guide missing");yield break;}
            yield return Snap("00-guide");
            if(!ClickLabel("知道了")||!ClickLabel("配置巡游")||!ClickLabel(rounds+" 轮 ·",true)){Fail("Configuration buttons missing");yield break;}
            if(mode=="solo"||mode=="mixed"){
                if(!ClickLabel("B · 玩家")||!ClickLabel("D · 玩家")||(mode=="solo"&&!ClickLabel("C · 玩家"))){Fail("Seat configuration failed");yield break;}
            }
            yield return Snap("00-seats");
            if(mode=="paced")yield return new WaitForSecondsRealtime(18f);
            started=Time.realtimeSinceStartup;
            if(mode=="timeout"){
                while(game.Match==null && Elapsed()<49)yield return new WaitForSecondsRealtime(.1f);
            }else if(!ClickLabel("开始巡游")){Fail("Start missing");yield break;}
            if(game.Match==null||game.Match.RoundLimit!=rounds){Fail("Wrong configured length");yield break;}
            yield return new WaitForSecondsRealtime(.8f);
            yield return Snap("01-shrine");
            if (!ClickLabel("符卡 ", true)) { Fail("Hand button missing."); yield break; }
            yield return Snap("01-hand");
            ClickLabel("符卡 ", true);
            game.SetOverview(true);
            yield return new WaitForSecondsRealtime(1.15f);
            yield return Snap("02-overview");
            game.SetOverview(false);
            int acts = 0, lastTurn = -1;
            var log = new List<string>();
            while (!game.Finished)
            {
                if (Time.realtimeSinceStartup - started > rounds*110+45) { Fail("Timed out before result."); yield break; }
                var m = game.Match;
                var node = QuickBoard.Nodes[m.Seats[m.ActiveSeat].Node];
                if (m.Turn != lastTurn) { lastTurn = m.Turn; log.Add($"turn={lastTurn} seat={m.ActiveSeat} time={Elapsed():F2}"); }
                yield return Snap("phase-" + game.Stage);
                if (m.Mist) yield return Snap("04-red-mist");
                if (game.Stage != "moving" && node.Region == "human-village") yield return Snap("03-village");
                if (game.Stage != "moving" && node.Region == "scarlet-mansion") yield return Snap("05-scarlet");
                if (game.Stage != "moving" && node.Region == "youkai-mountain") yield return Snap("06-mountain");
                if (mode != "timeout" && game.HumanTurn)
                {
                    if (game.Stage != "moving" && m.Options.Count > 0)
                    {
                        if(mode=="paced"){
                            long revision=m.Revision;
                            yield return new WaitForSecondsRealtime(m.Phase=="roll"?4.5f:m.Phase=="route"?5f:3f);
                            if(m.Revision!=revision)continue;
                        }
                        string id = m.AiChoice();
                        string label = m.Options.First(o => o.Id == id).Label;
                        if (id.StartsWith("spark:") && !HasLabel(label)) ClickLabel("极限火花   ·", true);
                        int page = 0;
                        while (!HasLabel(label) && page++ < 7 && ClickLabel("更多选择", true)) { }
                        if(id.StartsWith("invest:"))yield return Snap("investment-offer");
                        if (ClickLabel(label)){
                            acts++;
                            log.Add("action="+id+" message="+m.Message);
                            if(id.StartsWith("invest:"))yield return Snap("investment-done");
                            if(id.StartsWith("gap:")||id=="minus"||id=="plus"||id=="youmu"||id=="reimu")yield return Snap("skill-used");
                            if(id=="wind"||id=="charm"||id=="license"||id.StartsWith("spark:"))yield return Snap("card-used");
                        }
                    }
                }
                yield return new WaitForSecondsRealtime(.2f);
            }
            var finished = Elapsed();
            log.Add("audio="+string.Join(",",game.GetComponentsInChildren<AudioSource>(true)
                .Select(a=>(a.clip?a.clip.name:"oneshot")+":"+a.isPlaying)));
            while (game.Stage != "result") yield return null; 
            yield return new WaitForSecondsRealtime(.9f);
            yield return Snap("08-result");
            if(!ClickLabel("查看分项")){Fail("Result breakdown missing");yield break;}
            yield return Snap("08-scores");
            if (game.Match.Turn != rounds*4) { Fail("Unequal turn count."); yield break; }
            log.Add($"economy purchases={game.Match.Purchases} upgrades={game.Match.Upgrades} rents={game.Match.RentPayments} tolls={game.Match.TollPayments} tollCoins={game.Match.TollRevenue} fame={string.Join(",",game.Match.Seats.Select(s=>s.Fame))}");
            log.Add("scores=" + string.Join(",", Enumerable.Range(0,4).Select(i=>game.Match.Score(i))));
            if (!ClickLabel("再来一局")) { Fail("Result button missing."); yield break; }
            yield return null;
            if (game.Match == null || game.Match.Turn!=0 || game.Match.RoundLimit!=rounds || game.Finished) { Fail("Restart retained match."); yield break; }
            yield return Snap("09-restart");
            log.Add($"PASS mode={mode} seed={(mode=="timeout"?"automatic":seed.ToString())} completed={rounds*4} actionsSubmitted={acts} setupToResultSeconds={started-setupStarted+finished:F2} matchWallSeconds={finished:F2} restart=true gpu={SystemInfo.graphicsDeviceName}");
            File.WriteAllLines(Path.Combine(output, "run.txt"), log);
            Application.Quit(0);
        }

        Button FindButton(string label, bool prefix)
        {
            return game.GetComponentsInChildren<Button>(false).FirstOrDefault(b =>
            {
                var caption = b.GetComponentInChildren<TMP_Text>();
                return caption != null && (prefix ? caption.text.StartsWith(label, StringComparison.Ordinal) : caption.text == label);
            });
        }
        bool HasLabel(string label) => FindButton(label, false) != null;
        bool ClickLabel(string label, bool prefix = false)
        {
            var button = FindButton(label, prefix);
            if (button == null || !button.interactable) return false;
            button.onClick.Invoke();
            return true;
        }

        float Elapsed() => Time.realtimeSinceStartup - started;

        IEnumerator Snap(string id)
        {
            if (!pictures.Add(id)) yield break;
            yield return new WaitForEndOfFrame();
            var pixels = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output, id + ".png"), pixels.EncodeToPNG());
            Destroy(pixels);
        }

        void Fail(string reason)
        {
            File.WriteAllText(Path.Combine(output, "failed.txt"), reason);
            Application.Quit(1);
        }
    }
}
#endif
