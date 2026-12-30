// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using GP.BoardAuthoring;
using GP.Contracts;
using GP.Domain;
using GP.Session;
using NUnit.Framework;

namespace GP.Tests
{
    public sealed class SharedFixtureTests
    {
        [Test]
        public void BoardUsesTheSharedRingAndShortcuts()
        {
            BoardGraph graph = BoardFixture.ReadBoard();
            Assert.That(graph.NodeIds.Count, Is.EqualTo(24));
            Assert.That(graph.Edges.Count(edge => edge.Kind == EdgeKind.Main), Is.EqualTo(24));
            Assert.That(graph.Edges.Where(edge => edge.Kind == EdgeKind.Shortcut).Select(edge => edge.Id),
                Is.EqualTo(new[] { "e03_06", "e09_12", "e15_18" }));
            Assert.That(graph.Step("23", 1, "e23_00", true).NodeId, Is.EqualTo("00"));
            Assert.That(graph.Step("03", 1, "e03_06", false).Rejection, Is.EqualTo(StepRejection.ShortcutClosed));
        }

        [Test]
        public void SessionReplaysTheIndependentMidTurnAndFinalDigests()
        {
            var vectors = BoardFixture.ReadJson<SessionVectors>(BoardFixture.PackageRoot + "/Fixtures/session-v1.json");
            BoardGraph graph = BoardFixture.ReadBoard();
            byte[] seed = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
            var session = new LocalSession(graph, "match", "content", new[] { "a", "b" }, new[] { "02", "23" }, true, seed, 100);
            var roll = new ActionEnvelope(1, "r", 1, 0, ActionType.Roll);
            Assert.That(session.Submit("a", roll, 200).Events[0].Dice, Is.EqualTo(4));
            SessionSnapshot snapshot = session.Capture(300);
            Assert.That(snapshot.Digest, Is.EqualTo(vectors.midTurn));
            LocalSession restored = LocalSession.Restore(graph, "content", SessionSnapshot.Decode(snapshot.Encode(), vectors.midTurn), 90000);
            Assert.That(restored.Submit("a", roll, 90000).Revision, Is.EqualTo(1));
            Assert.That(restored.Submit("a", new ActionEnvelope(1, "c", 1, 1, ActionType.ChooseEdge, "e03_06"), 90100).Accepted, Is.True);
            Reply timeout = restored.Timeout(2, 2, 118100);
            Assert.That(timeout.Events.Select(item => item.Kind), Is.EqualTo(new[]
            {
                EventKind.Rolled, EventKind.Moved, EventKind.Moved, EventKind.Landed, EventKind.TurnStarted
            }));
            Assert.That(restored.Capture(118100).Digest, Is.EqualTo(vectors.final));
        }

        [Serializable]
        private sealed class SessionVectors
        {
            public string midTurn = "";
            public string final = "";
        }
    }
}
