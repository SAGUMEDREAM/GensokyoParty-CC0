// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using GP.Contracts;
using GP.Domain;

namespace GP.Session
{
    /// <summary>Single-writer authority. The host binds seats and supplies time in milliseconds.</summary>
    public sealed class LocalSession
    {
        public const long TurnBudgetMs = 30_000;
        public const long SettlementMs = 2_000;
        internal const int MinimumSeats = 2;
        internal const int MaximumSeats = 6;

        private readonly string topologyHash;
        private readonly string matchId;
        private readonly string contentHash;
        private readonly string[] seats;
        private readonly bool shortcutsOpen;
        private readonly TurnRules rules;
        private readonly List<AcceptedInput> history;
        private readonly Dictionary<(string Seat, string Action), AcceptedInput> previous =
            new Dictionary<(string Seat, string Action), AcceptedInput>();

        private TurnState state;
        private long deadlineMs;
        private long lastAcceptedMs;

        public LocalSession(BoardGraph graph, string matchId, string contentHash, IEnumerable<string> seatIds,
            IEnumerable<string> startNodes, bool shortcutsOpen, byte[] seed, long nowMs)
            : this(graph, matchId, contentHash, seatIds.ToArray(), shortcutsOpen,
                new TurnState(0, 1, 0, startNodes, 0, new DeterministicRandom(seed)),
                Array.Empty<AcceptedInput>(), TurnBudgetMs, nowMs)
        {
        }

        private LocalSession(BoardGraph graph, string matchId, string contentHash, string[] seats, bool shortcutsOpen,
            TurnState state, IEnumerable<AcceptedInput> history, long remainingMs, long nowMs)
        {
            if (graph == null)
                throw new ArgumentNullException(nameof(graph));
            if (!SnapshotEncoding.IsId(matchId) || !SnapshotEncoding.IsId(contentHash))
                throw new ArgumentException("Match and content IDs are required.");
            if (seats.Length < MinimumSeats || seats.Length > MaximumSeats || seats.Length != state.Positions.Count ||
                seats.Any(seat => !SnapshotEncoding.IsId(seat)) ||
                seats.Distinct(StringComparer.Ordinal).Count() != seats.Length ||
                state.Positions.Any(node => !graph.NodeIds.Contains(node, StringComparer.Ordinal)))
                throw new ArgumentException("The session needs two to six unique seats, each at a valid node.", nameof(seats));
            if (!ValidTime(nowMs))
                throw new ArgumentOutOfRangeException(nameof(nowMs));

            this.matchId = matchId;
            this.contentHash = contentHash;
            this.seats = seats;
            this.shortcutsOpen = shortcutsOpen;
            this.state = state;
            this.history = history.ToList();
            deadlineMs = nowMs + remainingMs;
            lastAcceptedMs = nowMs;
            topologyHash = SnapshotEncoding.Topology(graph);
            rules = new TurnRules(graph, shortcutsOpen);
            foreach (AcceptedInput entry in this.history)
            {
                if (entry.SeatId != null && entry.Envelope != null)
                    previous.Add((entry.SeatId, entry.Envelope.ActionId), entry);
            }
        }

        public SessionView GetView(string? authenticatedSeatId, long nowMs)
        {
            ValidateObservationTime(nowMs);
            var publicView = new PublicView(matchId, state.Revision, state.TurnId, seats[state.ActiveSeat],
                state.RemainingSteps == 0 ? TurnPhase.PreRoll : TurnPhase.RouteChoice,
                state.RemainingSteps, deadlineMs, seats.Select((seat, i) => new SeatPosition(seat, state.Positions[i])));
            if (authenticatedSeatId == null || Array.IndexOf(seats, authenticatedSeatId) < 0)
                return new SessionView(publicView, null);
            var own = new SeatView(authenticatedSeatId, LegalActions(authenticatedSeatId, nowMs));
            return new SessionView(publicView, own);
        }

        public Reply Submit(string authenticatedSeatId, ActionEnvelope? envelope, long nowMs)
        {
            if (Array.IndexOf(seats, authenticatedSeatId) < 0)
                return Reject(RejectCode.UnknownSeat);
            if (envelope == null || !ValidEnvelope(envelope))
                return Reject(RejectCode.InvalidEnvelope);
            if (previous.TryGetValue((authenticatedSeatId, envelope.ActionId), out AcceptedInput saved))
                return SameRequest(saved.Envelope!, envelope) ? saved.Reply : Reject(RejectCode.ActionIdConflict);

            RejectCode check = CheckInput(envelope.TurnId, envelope.ExpectedRevision, nowMs);
            if (check != RejectCode.None)
                return Reject(check);
            if (!StringComparer.Ordinal.Equals(seats[state.ActiveSeat], authenticatedSeatId))
                return Reject(RejectCode.WrongSeat);
            if (!ManualWindowOpen(nowMs))
                return Reject(RejectCode.ManualWindowClosed);
            if (!LegalActions(authenticatedSeatId, nowMs).Any(
                action => action.Type == envelope.Type && StringComparer.Ordinal.Equals(action.EdgeId, envelope.EdgeId)))
                return Reject(RejectCode.IllegalAction);
            return Advance(authenticatedSeatId, envelope, nowMs);
        }

        /// <summary>Explicit host input. A stale timer cannot settle a newer turn or decision.</summary>
        public Reply Timeout(long turnId, long expectedRevision, long nowMs)
        {
            RejectCode check = CheckInput(turnId, expectedRevision, nowMs);
            if (check != RejectCode.None)
                return Reject(check);
            if (ManualWindowOpen(nowMs))
                return Reject(RejectCode.TooEarly);
            return Advance(null, null, nowMs);
        }

        /// <summary>Captures private authority data and remaining budget for an explicit restore.</summary>
        public SessionSnapshot Capture(long nowMs)
        {
            ValidateObservationTime(nowMs);
            return new SessionSnapshot(contentHash, topologyHash, matchId, shortcutsOpen, seats, state,
                Math.Max(0, deadlineMs - nowMs), history.ToArray());
        }

        public static LocalSession Restore(BoardGraph graph, string contentHash, SessionSnapshot snapshot, long nowMs)
        {
            if (graph == null)
                throw new ArgumentNullException(nameof(graph));
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            if (!StringComparer.Ordinal.Equals(contentHash, snapshot.ContentHash) ||
                !StringComparer.Ordinal.Equals(SnapshotEncoding.Topology(graph), snapshot.TopologyHash))
                throw new ArgumentException("Snapshot content or board topology differs.", nameof(snapshot));
            return new LocalSession(graph, snapshot.MatchId, contentHash, snapshot.Seats, snapshot.ShortcutsOpen,
                snapshot.State, snapshot.History, snapshot.RemainingMs, nowMs);
        }

        private IEnumerable<LegalAction> LegalActions(string seatId, long nowMs)
        {
            if (!StringComparer.Ordinal.Equals(seatId, seats[state.ActiveSeat]) || !ManualWindowOpen(nowMs))
                return Array.Empty<LegalAction>();
            return state.RemainingSteps == 0
                ? new[] { new LegalAction(ActionType.Roll) }
                : rules.RouteChoices(state).Select(edge => new LegalAction(ActionType.ChooseEdge, edge.Id));
        }

        private Reply Advance(string? seatId, ActionEnvelope? envelope, long nowMs)
        {
            TurnAdvance? advance = rules.Advance(state, envelope?.EdgeId, timeout: envelope == null);
            if (advance == null)
                return Reject(RejectCode.CapacityExhausted);

            string actor = seats[state.ActiveSeat];
            TurnState next = advance.State;
            var events = new List<SessionEvent>();
            if (advance.Dice > 0)
                events.Add(new SessionEvent(events.Count, EventKind.Rolled, actor, state.NodeId, dice: advance.Dice));
            foreach (BoardEdge move in advance.Moves)
                events.Add(new SessionEvent(events.Count, EventKind.Moved, actor, move.ToNodeId, move.Id));
            if (advance.Landed)
            {
                events.Add(new SessionEvent(events.Count, EventKind.Landed, actor, next.Positions[state.ActiveSeat]));
                events.Add(new SessionEvent(events.Count, EventKind.TurnStarted, seats[next.ActiveSeat], next.NodeId));
            }
            Reply reply = Reply.Ack(next.Revision, events);
            var entry = new AcceptedInput(seatId, envelope, state.TurnId, state.Revision, nowMs - deadlineMs, reply);
            if (seatId != null && envelope != null)
                previous.Add((seatId, envelope.ActionId), entry);
            history.Add(entry);
            state = next;
            if (advance.Landed)
                deadlineMs = nowMs + TurnBudgetMs;
            lastAcceptedMs = nowMs;
            return reply;
        }

        private Reply Reject(RejectCode code) => Reply.Reject(state.Revision, code);

        private RejectCode CheckInput(long turnId, long revision, long nowMs)
        {
            if (turnId != state.TurnId)
                return RejectCode.StaleTurn;
            if (revision != state.Revision)
                return RejectCode.StaleRevision;
            return ValidTime(nowMs) && nowMs >= lastAcceptedMs ? RejectCode.None : RejectCode.InvalidTime;
        }

        private void ValidateObservationTime(long nowMs)
        {
            if (!ValidTime(nowMs) || nowMs < lastAcceptedMs)
                throw new ArgumentOutOfRangeException(nameof(nowMs));
        }

        private static bool ValidTime(long nowMs) => nowMs >= 0 && nowMs <= long.MaxValue - TurnBudgetMs;

        private bool ManualWindowOpen(long nowMs) => nowMs < deadlineMs - SettlementMs;

        // LocalMatch holds the previous seat's optional landing transaction before it
        // exposes this next movement turn. Existing M0/protocol sessions never call this.
        internal void ResumeTurnAfterSettlement(long nowMs)
        {
            ValidateObservationTime(nowMs);
            if(state.RemainingSteps!=0)throw new InvalidOperationException("A route is still pending.");
            deadlineMs=nowMs+TurnBudgetMs;
            lastAcceptedMs=nowMs;
        }

        internal static bool ValidEnvelope(ActionEnvelope envelope) =>
            envelope.ProtocolVersion == ActionEnvelope.CurrentVersion && SnapshotEncoding.IsId(envelope.ActionId) &&
            envelope.TurnId > 0 && envelope.ExpectedRevision >= 0 &&
            ((envelope.Type == ActionType.Roll && envelope.EdgeId == null) ||
             (envelope.Type == ActionType.ChooseEdge && SnapshotEncoding.IsId(envelope.EdgeId)));

        private static bool SameRequest(ActionEnvelope first, ActionEnvelope second) =>
            first.ProtocolVersion == second.ProtocolVersion && first.TurnId == second.TurnId &&
            first.ExpectedRevision == second.ExpectedRevision && first.Type == second.Type &&
            StringComparer.Ordinal.Equals(first.EdgeId, second.EdgeId);
    }
}
