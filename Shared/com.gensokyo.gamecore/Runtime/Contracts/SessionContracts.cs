// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace GP.Contracts
{
    public enum ActionType { Roll = 0, ChooseEdge = 1 }
    public enum TurnPhase { PreRoll, RouteChoice }
    public enum EventKind { Rolled = 0, Moved = 1, Landed = 2, TurnStarted = 3 }
    public enum RejectCode
    {
        None, UnknownSeat, InvalidEnvelope, ActionIdConflict, StaleTurn, StaleRevision,
        WrongSeat, InvalidTime, ManualWindowClosed, TooEarly, IllegalAction, CapacityExhausted
    }

    public sealed class ActionEnvelope
    {
        public const int CurrentVersion = 1;

        public ActionEnvelope(int protocolVersion, string actionId, long turnId, long expectedRevision, ActionType type, string? edgeId = null)
        {
            ProtocolVersion = protocolVersion;
            ActionId = actionId;
            TurnId = turnId;
            ExpectedRevision = expectedRevision;
            Type = type;
            EdgeId = edgeId;
        }

        public int ProtocolVersion { get; }
        public string ActionId { get; }
        public long TurnId { get; }
        public long ExpectedRevision { get; }
        public ActionType Type { get; }
        public string? EdgeId { get; }
    }

    public sealed class LegalAction
    {
        public LegalAction(ActionType type, string? edgeId = null) { Type = type; EdgeId = edgeId; }
        public ActionType Type { get; }
        public string? EdgeId { get; }
    }

    public sealed class SessionEvent
    {
        public SessionEvent(int order, EventKind kind, string seatId, string nodeId, string? edgeId = null, int dice = 0)
        {
            Order = order;
            Kind = kind;
            SeatId = seatId;
            NodeId = nodeId;
            EdgeId = edgeId;
            Dice = dice;
        }

        public int Order { get; }
        public EventKind Kind { get; }
        public string SeatId { get; }
        public string NodeId { get; }
        public string? EdgeId { get; }
        public int Dice { get; }
    }

    public sealed class Reply
    {
        private Reply(long revision, RejectCode rejection, IReadOnlyList<SessionEvent> events)
        {
            Revision = revision;
            Rejection = rejection;
            Events = events;
        }

        public bool Accepted => Rejection == RejectCode.None;
        public long Revision { get; }
        public RejectCode Rejection { get; }
        public IReadOnlyList<SessionEvent> Events { get; }

        public static Reply Ack(long revision, IEnumerable<SessionEvent> events) =>
            new Reply(revision, RejectCode.None, Array.AsReadOnly(events.ToArray()));

        public static Reply Reject(long revision, RejectCode code) =>
            new Reply(revision, code, Array.Empty<SessionEvent>());
    }

    public sealed class SeatPosition
    {
        public SeatPosition(string seatId, string nodeId) { SeatId = seatId; NodeId = nodeId; }
        public string SeatId { get; }
        public string NodeId { get; }
    }

    public sealed class PublicView
    {
        public PublicView(string matchId, long revision, long turnId, string activeSeatId, TurnPhase phase,
            int remainingSteps, long deadlineMs, IEnumerable<SeatPosition> seats)
        {
            MatchId = matchId;
            Revision = revision;
            TurnId = turnId;
            ActiveSeatId = activeSeatId;
            Phase = phase;
            RemainingSteps = remainingSteps;
            DeadlineMs = deadlineMs;
            Seats = Array.AsReadOnly(seats.ToArray());
        }

        public string MatchId { get; }
        public long Revision { get; }
        public long TurnId { get; }
        public string ActiveSeatId { get; }
        public TurnPhase Phase { get; }
        public int RemainingSteps { get; }
        public long DeadlineMs { get; }
        public IReadOnlyList<SeatPosition> Seats { get; }
    }

    public sealed class SeatView
    {
        public SeatView(string seatId, IEnumerable<LegalAction> legalActions)
        {
            SeatId = seatId;
            LegalActions = Array.AsReadOnly(legalActions.ToArray());
        }

        public string SeatId { get; }
        public IReadOnlyList<LegalAction> LegalActions { get; }
    }

    public sealed class SessionView
    {
        public SessionView(PublicView publicView, SeatView? own) { Public = publicView; Own = own; }
        public PublicView Public { get; }
        public SeatView? Own { get; }
    }
}
