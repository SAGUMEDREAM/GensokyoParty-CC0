// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using GP.Contracts;
using GP.Domain;

namespace GP.Session
{
    internal sealed class AcceptedInput
    {
        public AcceptedInput(string? seatId, ActionEnvelope? envelope, long turnId, long revision,
            long offsetFromDeadline, Reply reply)
        {
            SeatId = seatId;
            Envelope = envelope;
            TurnId = turnId;
            Revision = revision;
            OffsetFromDeadline = offsetFromDeadline;
            Reply = reply;
        }

        public string? SeatId { get; }
        public ActionEnvelope? Envelope { get; }
        public long TurnId { get; }
        public long Revision { get; }
        public long OffsetFromDeadline { get; }
        public Reply Reply { get; }
    }

    /// <summary>Private authority data. Keep the serialized bytes and digest off the client boundary.</summary>
    public sealed class SessionSnapshot
    {
        public const string FormatVersion = "session-snapshot-v1";

        internal SessionSnapshot(string contentHash, string topologyHash, string matchId, bool shortcutsOpen,
            string[] seats, TurnState state, long remainingMs, AcceptedInput[] history)
        {
            ContentHash = contentHash;
            TopologyHash = topologyHash;
            MatchId = matchId;
            ShortcutsOpen = shortcutsOpen;
            Seats = seats;
            State = state;
            RemainingMs = remainingMs;
            History = history;
        }

        internal string ContentHash { get; }
        internal string TopologyHash { get; }
        internal string MatchId { get; }
        internal bool ShortcutsOpen { get; }
        internal string[] Seats { get; }
        internal TurnState State { get; }
        internal long RemainingMs { get; }
        internal AcceptedInput[] History { get; }
        public string Digest => SnapshotEncoding.Hash(Encode());

        public byte[] Encode()
        {
            using var stream = new MemoryStream();
            var writer = new SnapshotEncoding.Writer(stream);
            writer.Text(FormatVersion);
            writer.Text(ContentHash);
            writer.Text(TopologyHash);
            writer.Text(MatchId);
            writer.Bool(ShortcutsOpen);
            writer.Long(State.Revision);
            writer.Long(State.TurnId);
            writer.Int(State.ActiveSeat);
            writer.Int(State.RemainingSteps);
            writer.Int(Seats.Length);
            for (int index = 0; index < Seats.Length; index++)
            {
                writer.Text(Seats[index]);
                writer.Text(State.Positions[index]);
            }
            writer.Long(RemainingMs);
            writer.Text(DeterministicRandom.AlgorithmVersion);
            writer.Raw(State.Random.GetSeedCopy());
            writer.Unsigned(State.Random.Counter);
            writer.Int(History.Length);
            foreach (AcceptedInput input in History)
            {
                writer.Bool(input.Envelope != null);
                writer.Long(input.OffsetFromDeadline);
                writer.Long(input.TurnId);
                writer.Long(input.Revision);
                if (input.Envelope != null)
                {
                    writer.Text(input.SeatId);
                    writer.Int(input.Envelope.ProtocolVersion);
                    writer.Text(input.Envelope.ActionId);
                    writer.Int((int)input.Envelope.Type);
                    writer.Text(input.Envelope.EdgeId);
                }
                writer.Int(input.Reply.Events.Count);
                foreach (SessionEvent item in input.Reply.Events)
                {
                    writer.Int((int)item.Kind);
                    writer.Text(item.SeatId);
                    writer.Text(item.NodeId);
                    writer.Text(item.EdgeId);
                    writer.Int(item.Dice);
                }
            }
            return stream.ToArray();
        }

        /// <summary>The host supplies the independently retained expected SHA-256 digest.</summary>
        public static SessionSnapshot Decode(byte[] encoded, string expectedDigest)
        {
            if (encoded == null)
                throw new ArgumentNullException(nameof(encoded));
            if (!StringComparer.Ordinal.Equals(SnapshotEncoding.Hash(encoded), expectedDigest))
                throw new FormatException("Snapshot digest mismatch.");

            var reader = new SnapshotEncoding.Reader(encoded);
            if (!StringComparer.Ordinal.Equals(reader.Text(), FormatVersion))
                throw new FormatException("Unsupported snapshot version.");
            string contentHash = reader.Id();
            string topologyHash = reader.Id();
            string matchId = reader.Id();
            bool shortcutsOpen = reader.Bool();
            long revision = reader.Long();
            long turnId = reader.Long();
            int activeSeat = reader.Int();
            int remainingSteps = reader.Int();
            int seatCount = reader.Count(10);
            if (seatCount < LocalSession.MinimumSeats || seatCount > LocalSession.MaximumSeats ||
                revision < 0 || turnId <= 0 || activeSeat < 0 || activeSeat >= seatCount ||
                remainingSteps < 0 || remainingSteps > 6)
                throw new FormatException("Invalid turn state.");

            var seats = new string[seatCount];
            var positions = new string[seatCount];
            var knownSeats = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < seatCount; index++)
            {
                seats[index] = reader.Id();
                if (!knownSeats.Add(seats[index]))
                    throw new FormatException("Duplicate seat in snapshot.");
                positions[index] = reader.Id();
            }

            long remainingMs = reader.Long();
            if (remainingMs < 0 || remainingMs > LocalSession.TurnBudgetMs ||
                !StringComparer.Ordinal.Equals(reader.Text(), DeterministicRandom.AlgorithmVersion))
                throw new FormatException("Invalid deadline budget or random algorithm.");
            var random = new DeterministicRandom(reader.Raw(32), reader.Unsigned());
            int historyCount = reader.Count(29);
            if (historyCount != revision || turnId - 1 > revision)
                throw new FormatException("Invalid state revision for the accepted input history.");

            var history = new AcceptedInput[historyCount];
            var actionIds = new HashSet<(string Seat, string Action)>();
            long historyTurn = 1;
            for (int index = 0; index < historyCount; index++)
            {
                bool manual = reader.Bool();
                long offsetMs = reader.Long();
                long inputTurn = reader.Long();
                long inputRevision = reader.Long();
                if (inputRevision != index || inputTurn != historyTurn || offsetMs < -LocalSession.TurnBudgetMs ||
                    manual != (offsetMs < -LocalSession.SettlementMs))
                    throw new FormatException("Invalid accepted input metadata.");

                string? seat = null;
                ActionEnvelope? envelope = null;
                if (manual)
                {
                    seat = reader.Id();
                    int protocol = reader.Int();
                    string actionId = reader.Id();
                    var type = (ActionType)reader.Int();
                    envelope = new ActionEnvelope(protocol, actionId, inputTurn, inputRevision, type, reader.Text());
                    if (seat != seats[(int)((inputTurn - 1) % seatCount)] || !LocalSession.ValidEnvelope(envelope) ||
                        !actionIds.Add((seat, actionId)))
                        throw new FormatException("Invalid or duplicate accepted action.");
                }

                int eventCount = reader.Count(20);
                if (eventCount < 1 || eventCount > 9)
                    throw new FormatException("Invalid number of turn events.");
                var events = new SessionEvent[eventCount];
                for (int order = 0; order < eventCount; order++)
                {
                    var kind = (EventKind)reader.Int();
                    string eventSeat = reader.Id();
                    string node = reader.Id();
                    string? edge = reader.Text();
                    int dice = reader.Int();
                    if (!knownSeats.Contains(eventSeat) || !ValidEvent(kind, edge, dice))
                        throw new FormatException("Invalid turn event.");
                    events[order] = new SessionEvent(order, kind, eventSeat, node, edge, dice);
                }
                if (events[eventCount - 1].Kind == EventKind.TurnStarted)
                    historyTurn++;
                history[index] = new AcceptedInput(seat, envelope, inputTurn, inputRevision, offsetMs, Reply.Ack(index + 1L, events));
            }
            if (!reader.End || historyTurn != turnId || activeSeat != (turnId - 1) % seatCount)
                throw new FormatException("Snapshot has inconsistent state or trailing bytes.");

            var state = new TurnState(revision, turnId, activeSeat, positions, remainingSteps, random);
            return new SessionSnapshot(contentHash, topologyHash, matchId, shortcutsOpen, seats, state, remainingMs, history);
        }

        private static bool ValidEvent(EventKind kind, string? edge, int dice)
        {
            switch (kind)
            {
                case EventKind.Rolled: return edge == null && dice >= 1 && dice <= 6;
                case EventKind.Moved: return SnapshotEncoding.IsId(edge) && dice == 0;
                case EventKind.Landed:
                case EventKind.TurnStarted: return edge == null && dice == 0;
                default: return false;
            }
        }
    }

    internal static class SnapshotEncoding
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static bool IsId(string? id)
        {
            if (id == null || string.IsNullOrWhiteSpace(id))
                return false;
            try { Utf8.GetByteCount(id); return true; }
            catch (EncoderFallbackException) { return false; }
        }

        public static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        public static string Topology(BoardGraph graph)
        {
            using var stream = new MemoryStream();
            var writer = new Writer(stream);
            writer.Text("board-v1");
            writer.Int(graph.NodeIds.Count);
            foreach (string node in graph.NodeIds)
                writer.Text(node);
            writer.Int(graph.Edges.Count);
            foreach (BoardEdge edge in graph.Edges)
            {
                writer.Text(edge.Id);
                writer.Text(edge.FromNodeId);
                writer.Text(edge.ToNodeId);
                writer.Int((int)edge.Kind);
            }
            return Hash(stream.ToArray());
        }

        internal sealed class Writer
        {
            private readonly MemoryStream stream;

            public Writer(MemoryStream stream) => this.stream = stream;
            public void Raw(byte[] value) => stream.Write(value, 0, value.Length);
            public void Bool(bool value) => stream.WriteByte(value ? (byte)1 : (byte)0);

            public void Int(int value)
            {
                Span<byte> buffer = stackalloc byte[sizeof(int)];
                BinaryPrimitives.WriteInt32BigEndian(buffer, value);
                stream.Write(buffer);
            }

            public void Long(long value) => Unsigned(unchecked((ulong)value));

            public void Unsigned(ulong value)
            {
                Span<byte> buffer = stackalloc byte[sizeof(ulong)];
                BinaryPrimitives.WriteUInt64BigEndian(buffer, value);
                stream.Write(buffer);
            }

            public void Text(string? value)
            {
                if (value == null)
                {
                    Int(-1);
                    return;
                }
                byte[] utf8 = Utf8.GetBytes(value);
                Int(utf8.Length);
                Raw(utf8);
            }
        }

        internal sealed class Reader
        {
            private readonly byte[] data;
            private int offset;

            public Reader(byte[] data) => this.data = data;
            public bool End => offset == data.Length;
            public byte[] Raw(int count) => Next(count).ToArray();
            public int Int() => BinaryPrimitives.ReadInt32BigEndian(Next(sizeof(int)));
            public long Long() => BinaryPrimitives.ReadInt64BigEndian(Next(sizeof(long)));
            public ulong Unsigned() => BinaryPrimitives.ReadUInt64BigEndian(Next(sizeof(ulong)));

            public bool Bool()
            {
                byte value = Next(1)[0];
                if (value > 1)
                    throw new FormatException("Invalid snapshot flag.");
                return value == 1;
            }

            public int Count(int minimumItemBytes)
            {
                int count = Int();
                if (count < 0 || count > (data.Length - offset) / minimumItemBytes)
                    throw new FormatException("Invalid snapshot list length.");
                return count;
            }

            public string? Text()
            {
                int count = Int();
                if (count == -1)
                    return null;
                try { return Utf8.GetString(Next(count)); }
                catch (DecoderFallbackException error) { throw new FormatException("Invalid snapshot UTF-8.", error); }
            }

            public string Id()
            {
                string? value = Text();
                if (value == null || string.IsNullOrWhiteSpace(value))
                    throw new FormatException("Missing snapshot ID.");
                return value;
            }

            private ReadOnlySpan<byte> Next(int count)
            {
                if (count < 0 || count > data.Length - offset)
                    throw new FormatException("Invalid snapshot length.");
                var result = new ReadOnlySpan<byte>(data, offset, count);
                offset += count;
                return result;
            }
        }
    }
}
