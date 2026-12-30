// SPDX-License-Identifier: CC0-1.0
#if GP_M0_BUILD_PROOF
using System;
using System.Linq;
using GP.Contracts;
using GP.Domain;
using GP.Session;
using UnityEngine;

namespace GP.Graybox
{
    internal static class M0PlayerFixture
    {
        public static void Verify(BoardGraph graph, TextAsset source)
        {
            var vectors = JsonUtility.FromJson<SessionVectors>(source.text);
            byte[] seed = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
            var session = new LocalSession(graph, "match", "content", new[] { "a", "b" }, new[] { "02", "23" },
                true, seed, 100);
            var roll = new ActionEnvelope(1, "r", 1, 0, ActionType.Roll);

            Require(session.Submit("a", roll, 200).Events[0].Dice == 4, "roll");
            SessionSnapshot snapshot = session.Capture(300);
            Require(snapshot.Digest == vectors.midTurn, "midTurn");
            LocalSession restored = LocalSession.Restore(graph, "content",
                SessionSnapshot.Decode(snapshot.Encode(), vectors.midTurn), 90000);
            Require(restored.Submit("a", roll, 90000).Revision == 1, "duplicate");
            var choose = new ActionEnvelope(1, "c", 1, 1, ActionType.ChooseEdge, "e03_06");
            Require(restored.Submit("a", choose, 90100).Accepted, "route");
            Reply timeout = restored.Timeout(2, 2, 118100);
            Require(timeout.Events.Select(item => item.Kind).SequenceEqual(new[]
            {
                EventKind.Rolled, EventKind.Moved, EventKind.Moved, EventKind.Landed, EventKind.TurnStarted
            }), "final events");
            Require(restored.Capture(118100).Digest == vectors.final, "final digest");
            Debug.Log($"GP M0 fixture PASS mid={vectors.midTurn} final={vectors.final}");
        }

        private static void Require(bool condition, string item)
        {
            if (!condition)
                throw new InvalidOperationException($"GP M0 fixture failed at {item}");
        }

        [Serializable]
        private sealed class SessionVectors
        {
            public string midTurn = "";
            public string final = "";
        }
    }
}
#endif
