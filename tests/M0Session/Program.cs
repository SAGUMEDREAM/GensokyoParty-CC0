// SPDX-License-Identifier: CC0-1.0
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using GP.Contracts;
using GP.Domain;
using GP.Session;

internal static class Program
{
    private static readonly byte[] Seed = Enumerable.Range(0, 32).Select(x => (byte)x).ToArray();
    private static readonly BoardGraph Board = ReadBoard();
    private static int assertions;

    private static int Main()
    {
        Action[] cases = { ManualTurn, InvalidInputs, TimeoutAtCutoff, ReplayAfterRestore, Projection, SuccessiveChoices, InvalidConfiguration };
        int failures = 0;
        foreach (Action test in cases)
        {
            try { test(); Console.WriteLine($"PASS {test.Method.Name}"); }
            catch (Exception error) { failures++; Console.Error.WriteLine($"FAIL {test.Method.Name}: {error}"); }
        }
        Console.WriteLine($"{cases.Length - failures}/{cases.Length} cases, {assertions} assertions");
        return failures == 0 ? 0 : 1;
    }

    private static LocalSession Start(bool shortcuts = true, long time = 100) =>
        new LocalSession(Board, "match", "content", new[] { "a", "b" }, new[] { "02", "23" }, shortcuts, Seed, time);

    private static ActionEnvelope Roll(string id = "r", long turn = 1, long revision = 0) =>
        new ActionEnvelope(1, id, turn, revision, ActionType.Roll);

    private static ActionEnvelope Choose(string id, string edge) =>
        new ActionEnvelope(1, id, 1, 1, ActionType.ChooseEdge, edge);

    private static void ManualTurn()
    {
        LocalSession session = Start();
        Check(session.GetView("a", 100).Own!.LegalActions.Single().Type == ActionType.Roll, "opening legal action");
        Reply roll = session.Submit("a", Roll(), 110);
        Check(roll.Accepted && roll.Revision == 1 && roll.Events.Count == 2, "roll advances to junction");
        Check(roll.Events[0].Kind == EventKind.Rolled && roll.Events[0].Dice == 4, "known first D6");
        Check(roll.Events[1].EdgeId == "e02_03", "one automatic step");
        SessionView view = session.GetView("a", 110);
        Check(view.Public.RemainingSteps == 3 && view.Public.Phase == TurnPhase.RouteChoice, "remaining steps");
        Check(view.Own!.LegalActions.Select(x => x.EdgeId).SequenceEqual(new[] { "e03_04", "e03_06" }), "legal edge order");
        Reply choice = session.Submit("a", Choose("c", "e03_06"), 111);
        Check(choice.Accepted && choice.Revision == 2 && choice.Events.Count == 5, "choice completes turn");
        Check(choice.Events.Take(3).Select(x => x.EdgeId).SequenceEqual(new[] { "e03_06", "e06_07", "e07_08" }), "ordered traversed edges");
        Check(choice.Events.Count(x => x.Kind == EventKind.Landed) == 1 && choice.Events[3].NodeId == "08", "one landing");
        Check(choice.Events.Select(x => x.Order).SequenceEqual(Enumerable.Range(0, 5)), "event order");
        Check(session.GetView("b", 111).Public.Seats.Select(x => x.NodeId).SequenceEqual(new[] { "08", "23" }), "per-seat positions");
        Reply next = session.Submit("b", Roll("r", 2, 2), 112);
        Check(next.Accepted && next.Events[0].Dice == 2 && next.Events[3].NodeId == "01", "new seat can reuse ID and draws next D6");
        Check(session.GetView("a", 112).Public.ActiveSeatId == "a", "cyclic seat order");
    }

    private static void InvalidInputs()
    {
        LocalSession session = Start();
        string initial = session.Capture(100).Digest;
        Check(session.Submit("outsider", Roll(), 100).Rejection == RejectCode.UnknownSeat, "seat identity");
        Check(session.Submit("b", Roll(), 100).Rejection == RejectCode.WrongSeat, "active seat required");
        Check(session.Submit("a", new ActionEnvelope(2, "r", 1, 0, ActionType.Roll), 100).Rejection == RejectCode.InvalidEnvelope, "protocol required");
        Check(session.Submit("a", new ActionEnvelope(1, "r", 1, 0, ActionType.Roll, "6"), 100).Rejection == RejectCode.InvalidEnvelope, "ROLL cannot carry a dice or edge argument");
        Check(session.Submit("a", new ActionEnvelope(1, "r", 1, 0, (ActionType)99), 100).Rejection == RejectCode.InvalidEnvelope, "unsupported action");
        Check(session.Submit("a", Roll(turn: 2), 100).Rejection == RejectCode.StaleTurn, "turn required");
        Check(session.Submit("a", Roll(revision: 1), 100).Rejection == RejectCode.StaleRevision, "revision required");
        Check(session.Submit("a", Roll(), -1).Rejection == RejectCode.InvalidTime, "negative host time");
        Check(session.Submit("a", Roll(), long.MaxValue).Rejection == RejectCode.InvalidTime, "overflowing host time");
        Check(session.Timeout(1, 0, 27999).Rejection == RejectCode.TooEarly, "early timeout");
        Check(session.Capture(100).Digest == initial, "all initial rejections keep private state");
        Reply first = session.Submit("a", Roll(), 110);
        string junction = session.Capture(110).Digest;
        Check(session.Submit("a", Choose("r", "e03_04"), 110).Rejection == RejectCode.ActionIdConflict, "valid changed request conflicts");
        Check(session.Submit("a", Choose("c", "e04_05"), 110).Rejection == RejectCode.IllegalAction, "non-outgoing edge");
        Check(session.Submit("a", Choose("c", "e03_04"), 109).Rejection == RejectCode.InvalidTime, "backward host time");
        Check(session.Submit("a", Roll("other", 1, 1), 110).Rejection == RejectCode.IllegalAction, "cannot reroll at junction");
        Check(session.Capture(110).Digest == junction, "junction rejections keep private state");
        Check(session.Submit("a", Choose("c", "e03_04"), 111).Accepted, "retry after rejection");
        string current = session.Capture(111).Digest;
        Check(ReferenceEquals(first, session.Submit("a", Roll(), 99999)), "old duplicate returns original reply");
        Check(session.Capture(111).Digest == current, "duplicate retains current state and random cursor");
    }

    private static void TimeoutAtCutoff()
    {
        LocalSession session = Start();
        Check(session.Submit("a", Roll(), 28099).Accepted, "last millisecond of manual window");
        Check(session.GetView("a", 28100).Own!.LegalActions.Count == 0, "manual actions closed at 28 seconds");
        Check(session.GetView("a", 28100).Public.RemainingSteps == 3, "view does not fire timeout");
        Check(session.Submit("a", Choose("c", "e03_06"), 28100).Rejection == RejectCode.ManualWindowClosed, "junction shares original turn budget");
        Check(session.Timeout(1, 0, 28100).Rejection == RejectCode.StaleRevision, "stale timeout");
        Reply timed = session.Timeout(1, 1, 28100);
        Check(timed.Accepted && timed.Events[0].EdgeId == "e03_04", "timeout takes main edge");
        Check(timed.Events.Count(x => x.Kind == EventKind.Landed) == 1, "timeout lands once");
        Check(session.Timeout(1, 1, 28100).Rejection == RejectCode.StaleTurn, "duplicate timeout cannot land twice");
        Check(session.GetView("b", 28100).Public.DeadlineMs == 58100, "next seat gets a fresh budget");
        Reply autoRoll = Start().Timeout(1, 0, 28100);
        Check(autoRoll.Accepted && autoRoll.Events[0].Dice == 4 && autoRoll.Events.Count(x => x.Kind == EventKind.Landed) == 1, "timeout rolls and finishes across junction");
        Reply closed = Start(false).Submit("a", Roll(), 110);
        Check(closed.Accepted && closed.Events.Any(x => x.Kind == EventKind.Landed && x.NodeId == "06"), "closed shortcut is not a choice");
    }

    private static void ReplayAfterRestore()
    {
        LocalSession running = Start();
        Reply roll = running.Submit("a", Roll(), 200);
        SessionSnapshot snapshot = running.Capture(300);
        Check(snapshot.Digest == "89cb58d803c111d73f78e920575caa0450b3c067099bc1a00f1263350088884c", "independent snapshot digest vector");
        byte[] bytes = snapshot.Encode();
        SessionSnapshot loaded = SessionSnapshot.Decode(bytes, snapshot.Digest);
        Check(loaded.Encode().SequenceEqual(bytes), "canonical byte round trip");
        LocalSession restored = LocalSession.Restore(ReadBoard(), "content", loaded, 90000);
        Check(restored.GetView("a", 90000).Public.DeadlineMs == 119800, "restore rebases remaining budget");
        Check(restored.Capture(90000).Digest == snapshot.Digest, "absolute host origin excluded");
        Reply replayed = restored.Submit("a", Roll(), 90000);
        Check(replayed.Accepted && replayed.Revision == roll.Revision && EventTrace(replayed) == EventTrace(roll),
            "snapshot reconstructs original ACK by value");
        Check(restored.Submit("a", Choose("r", "e03_06"), 90000).Rejection == RejectCode.ActionIdConflict, "snapshot retains conflicting request");
        Reply left = running.Submit("a", Choose("c", "e03_06"), 400);
        Reply right = restored.Submit("a", Choose("c", "e03_06"), 90100);
        Check(EventTrace(left) == EventTrace(right), "restored ordered events");
        Reply timed = running.Timeout(2, 2, 28400);
        Reply restoredTimed = restored.Timeout(2, 2, 118100);
        Check(EventTrace(timed) == "0:Rolled:b:23::2|1:Moved:b:00:e23_00:0|2:Moved:b:01:e00_01:0|3:Landed:b:01::0|4:TurnStarted:a:08::0",
            "fixed final events");
        Check(EventTrace(restoredTimed) == EventTrace(timed), "restored RNG cursor and final events");
        string final = running.Capture(28400).Digest;
        Check(final == "71c507b6cdf7d730331f2ef900664c87d7747a5f9ce52034bb672038f7e54ee7", "independent final private state");
        Check(final == restored.Capture(118100).Digest, "restored final private state");
        SessionSnapshot finalLoaded = SessionSnapshot.Decode(restored.Capture(118100).Encode(), final);
        Check(finalLoaded.Digest == final, "final snapshot containing timeout decodes");
        Check(running.GetView("a", 28400).Public.Seats[1].NodeId == "01", "fixed final landing");
        Expect<ArgumentException>(() => LocalSession.Restore(Board, "different", snapshot, 0), "content identity on restore");
        var modified = new BoardGraph(Board.NodeIds, Board.Edges.Where(x => x.Id != "e03_06"));
        Expect<ArgumentException>(() => LocalSession.Restore(modified, "content", snapshot, 0), "topology on restore");
        Expect<ArgumentOutOfRangeException>(() => LocalSession.Restore(Board, "content", snapshot, long.MaxValue), "restore clock overflow");
        byte[] altered = (byte[])bytes.Clone();
        altered[4] ^= 1;
        Expect<FormatException>(() => SessionSnapshot.Decode(altered, snapshot.Digest), "altered bytes fail integrity");
        Expect<FormatException>(() => SessionSnapshot.Decode(altered, Digest(altered)), "unknown version fails even with matching digest");
        byte[] truncated = bytes.Take(bytes.Length - 1).ToArray();
        Expect<FormatException>(() => SessionSnapshot.Decode(truncated, Digest(truncated)), "truncated record fails with matching digest");
        byte[] trailing = bytes.Append((byte)0).ToArray();
        Expect<FormatException>(() => SessionSnapshot.Decode(trailing, Digest(trailing)), "trailing bytes fail with matching digest");
        LocalSession expired = LocalSession.Restore(Board, "content", running.Capture(99999), 0);
        Check(expired.Timeout(3, 3, 0).Accepted, "expired snapshot resumes with zero budget");
    }

    private static void Projection()
    {
        LocalSession session = Start();
        SessionView spectator = session.GetView(null, 100);
        Check(spectator.Own == null, "spectator public view");
        Check(session.GetView("outsider", 100).Own == null, "unknown caller has no own view");
        Check(session.GetView("b", 100).Own!.LegalActions.Count == 0, "inactive seat cannot submit legal action");
        string before = session.Capture(100).Digest;
        string[] viewProps = typeof(SessionView).GetProperties().Select(p => p.Name).OrderBy(x => x).ToArray();
        Check(viewProps.SequenceEqual(new[] { "Own", "Public" }), "view DTO allowlist");
        Check(typeof(PublicView).GetProperties().Select(p => p.Name).OrderBy(x => x).SequenceEqual(
            new[] { "ActiveSeatId", "DeadlineMs", "MatchId", "Phase", "RemainingSteps", "Revision", "Seats", "TurnId" }), "public field allowlist");
        Check(typeof(SeatView).GetProperties().Select(p => p.Name).OrderBy(x => x).SequenceEqual(
            new[] { "LegalActions", "SeatId" }), "own field allowlist");
        Check(session.Capture(100).Digest == before, "projections leave authority unchanged");
        SessionView earlier = session.GetView("a", 100);
        session.Timeout(1, 0, 28100);
        Check(earlier.Public.Seats[0].NodeId == "02" && earlier.Public.Revision == 0, "retained projections are immutable snapshots");
        Check(session.GetView("b", 28100).Own!.SeatId == "b", "private view bound to current caller");
    }

    private static void SuccessiveChoices()
    {
        var graph = new BoardGraph(Board.NodeIds, Board.Edges.Append(new BoardEdge("e06_12", "06", "12", EdgeKind.Shortcut)));
        var session = new LocalSession(graph, "match", "content", new[] { "a", "b" }, new[] { "02", "23" }, true, Seed, 100);
        session.Submit("a", Roll(), 110);
        Reply choice = session.Submit("a", Choose("c", "e03_06"), 111);
        Check(choice.Events.Count == 1 && session.GetView("a", 111).Public.RemainingSteps == 2, "second choice pauses after one selected edge");
        Check(session.GetView("a", 111).Own!.LegalActions.Count == 2, "second junction choices");
        Reply timeout = session.Timeout(1, 2, 28100);
        Check(timeout.Accepted && timeout.Events[2].NodeId == "08", "timeout completes remaining steps on main route");
    }

    private static void InvalidConfiguration()
    {
        var broken = new BoardGraph(Board.NodeIds, Board.Edges.Where(x => x.Id != "e23_00"));
        Expect<ArgumentException>(() => new LocalSession(broken, "match", "content", new[] { "a", "b" }, new[] { "02", "23" }, true, Seed, 0), "main route must be complete");
        Expect<ArgumentException>(() => new LocalSession(Board, "match", "content", new[] { "a", "a" }, new[] { "02", "23" }, true, Seed, 0), "seat IDs must be unique");
        LocalSession StartWithSeats(int count) => new LocalSession(Board, "match", "content",
            Enumerable.Range(1, count).Select(i => $"seat-{i}"), Enumerable.Repeat("02", count), true, Seed, 0);
        Expect<ArgumentException>(() => StartWithSeats(1), "minimum of two seats");
        Expect<ArgumentException>(() => StartWithSeats(7), "maximum of six seats");
        Check(StartWithSeats(6).GetView(null, 0).Public.Seats.Count == 6, "six seats accepted");
    }

    private static string EventTrace(Reply reply) => string.Join("|", reply.Events.Select(
        x => $"{x.Order}:{x.Kind}:{x.SeatId}:{x.NodeId}:{x.EdgeId}:{x.Dice}"));

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void Check(bool condition, string context)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(context);
    }

    private static void Expect<T>(Action subject, string context) where T : Exception
    {
        assertions++;
        try { subject(); }
        catch (T) { return; }
        throw new InvalidOperationException(context);
    }

    private static BoardGraph ReadBoard()
    {
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "board-v1.json")));
        return new BoardGraph(json.RootElement.GetProperty("nodes").EnumerateArray().Select(x => x.GetString()!),
            json.RootElement.GetProperty("edges").EnumerateArray().Select(x => new BoardEdge(
                x.GetProperty("id").GetString()!, x.GetProperty("from").GetString()!, x.GetProperty("to").GetString()!,
                x.GetProperty("kind").GetString() == "main" ? EdgeKind.Main : EdgeKind.Shortcut)));
    }
}
