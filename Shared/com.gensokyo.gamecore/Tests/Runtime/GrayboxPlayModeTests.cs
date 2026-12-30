// SPDX-License-Identifier: CC0-1.0
#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using GP.Contracts;
using GP.Graybox;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GP.Tests
{
    public sealed class GrayboxPlayModeTests
    {
        private const string ScenePath = "Assets/GensokyoPartyM0Graybox/M0Graybox.unity";
        private Scene loaded;
        private bool loadedByTest;

        [UnitySetUp]
        public IEnumerator OpenPlayground()
        {
            loaded = SceneManager.GetSceneByPath(ScenePath);
            loadedByTest = !loaded.isLoaded;
            if (loadedByTest)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
                loaded = SceneManager.GetSceneByPath(ScenePath);
            }
            Assert.That(loaded.isLoaded, Is.True);
        }

        [UnityTearDown]
        public IEnumerator ClosePlayground()
        {
            if (loadedByTest && loaded.IsValid() && loaded.isLoaded)
                yield return SceneManager.UnloadSceneAsync(loaded);
        }

        [UnityTest]
        public IEnumerator RollChoiceAnimationAndLandingFollowTheSharedSession()
        {
            GrayboxGame game = GetGame();
            long clock = 100;
            game.ResetMatch(() => clock, Enumerable.Range(0, 32).Select(index => (byte)index).ToArray());
            Button roll = FindButton(game, "Roll");
            Assert.That(roll.interactable, Is.True);
            roll.onClick.Invoke();
            Assert.That(game.View.Phase, Is.EqualTo(TurnPhase.RouteChoice));
            Assert.That(game.View.Seats[0].NodeId, Is.EqualTo("03"));
            Assert.That(game.IsAnimating, Is.True);
            yield return new WaitUntil(() => !game.IsAnimating);
            Button shortcut = FindButton(game, "e03_06");
            Assert.That(shortcut.interactable, Is.True);
            shortcut.onClick.Invoke();
            Assert.That(game.View.ActiveSeatId, Is.EqualTo("seat-2"));
            Assert.That(game.View.Seats[0].NodeId, Is.EqualTo("06"));
            yield return new WaitUntil(() => !game.IsAnimating);
            Assert.That(game.LastLandingText, Does.Contain("06"));
            Transform token = game.transform.Find("2D Seats/seat-1");
            Assert.That(Vector3.Distance(token.position, game.transform.Find("Nodes/06").position), Is.LessThan(1.2f));
        }

        [UnityTest]
        public IEnumerator TrustedCutoffFinishesTurnAndSeparatesPiecesAtStart()
        {
            GrayboxGame game = GetGame();
            long clock = 100;
            game.ResetMatch(() => clock, Enumerable.Range(0, 32).Select(index => (byte)index).ToArray());
            Transform seats = game.transform.Find("2D Seats");
            Assert.That(seats.Cast<Transform>().Select(seat => seat.position).Distinct().Count(), Is.EqualTo(6));
            clock = 28099;
            yield return null;
            Assert.That(game.View.Revision, Is.EqualTo(0));
            clock = 28100;
            yield return null;
            Assert.That(game.View.Revision, Is.EqualTo(1));
            Assert.That(game.View.ActiveSeatId, Is.EqualTo("seat-2"));
            Assert.That(game.View.Seats[0].NodeId, Is.EqualTo("04"));
            yield return new WaitUntil(() => !game.IsAnimating);
            Assert.That(game.LastLandingText, Does.Contain("04"));
        }

        private GrayboxGame GetGame() =>
            loaded.GetRootGameObjects().Single(root => root.name == "M0 Graybox").GetComponent<GrayboxGame>();

        private static Button FindButton(GrayboxGame game, string id) =>
            game.GetComponentsInChildren<Button>(true).Single(button => button.name == id);
    }
}
#endif
