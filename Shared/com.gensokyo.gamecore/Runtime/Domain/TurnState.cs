// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace GP.Domain
{
    /// <summary>The immutable authority state between player decisions.</summary>
    public sealed class TurnState
    {
        public TurnState(long revision, long turnId, int activeSeat, IEnumerable<string> positions,
            int remainingSteps, DeterministicRandom random)
        {
            Revision = revision;
            TurnId = turnId;
            ActiveSeat = activeSeat;
            Positions = Array.AsReadOnly(positions.ToArray());
            RemainingSteps = remainingSteps;
            Random = random;
        }

        public long Revision { get; }
        public long TurnId { get; }
        public int ActiveSeat { get; }
        public IReadOnlyList<string> Positions { get; }
        public string NodeId => Positions[ActiveSeat];
        public int RemainingSteps { get; }
        public DeterministicRandom Random { get; }
    }

    public sealed class TurnAdvance
    {
        internal TurnAdvance(TurnState state, IReadOnlyList<BoardEdge> moves, int dice, bool landed)
        {
            State = state;
            Moves = moves;
            Dice = dice;
            Landed = landed;
        }

        public TurnState State { get; }
        public IReadOnlyList<BoardEdge> Moves { get; }
        public int Dice { get; }
        public bool Landed { get; }
    }

    /// <summary>Pure turn progression over an immutable graph and state.</summary>
    public sealed class TurnRules
    {
        private readonly BoardGraph graph;
        private readonly bool shortcutsOpen;
        private readonly Dictionary<string, IReadOnlyList<BoardEdge>> routes;

        public TurnRules(BoardGraph graph, bool shortcutsOpen)
        {
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
            this.shortcutsOpen = shortcutsOpen;
            routes = graph.Edges.Where(edge => shortcutsOpen || edge.Kind == EdgeKind.Main)
                .GroupBy(edge => edge.FromNodeId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<BoardEdge>)Array.AsReadOnly(group.ToArray()),
                    StringComparer.Ordinal);
            if (graph.NodeIds.Count == 0 || graph.NodeIds.Any(node => !routes.TryGetValue(node, out IReadOnlyList<BoardEdge> edges) ||
                edges.Count(edge => edge.Kind == EdgeKind.Main) != 1))
                throw new ArgumentException("Each node needs one main exit.", nameof(graph));

            string start = graph.NodeIds[0];
            var visited = new HashSet<string>(StringComparer.Ordinal);
            string current = start;
            while (visited.Add(current))
                current = MainEdge(current).ToNodeId;
            if (!StringComparer.Ordinal.Equals(current, start) || visited.Count != graph.NodeIds.Count)
                throw new ArgumentException("Main exits must form one closed ring.", nameof(graph));
        }

        public IReadOnlyList<BoardEdge> RouteChoices(TurnState state) =>
            state.RemainingSteps == 0 ? Array.Empty<BoardEdge>() : routes[state.NodeId];

        /// <summary>Advances a validated manual choice or the authority's default route.</summary>
        public TurnAdvance? Advance(TurnState state, string? edgeId, bool timeout)
        {
            if (state.Revision == long.MaxValue)
                return null;

            string node = state.NodeId;
            int remaining = state.RemainingSteps;
            int dice = 0;
            DeterministicRandom random = state.Random;
            if (remaining == 0)
            {
                DeterministicRandom.Draw roll;
                try { roll = random.DrawD6(); }
                catch (InvalidOperationException) { return null; }
                dice = (int)roll.Value;
                remaining = dice;
                random = roll.Next;
            }

            var moves = new List<BoardEdge>();
            while (remaining > 0)
            {
                IReadOnlyList<BoardEdge> outgoing = routes[node];
                if (edgeId == null && !timeout && outgoing.Count > 1)
                    break;
                BoardEdge edge = edgeId == null
                    ? MainEdge(node)
                    : outgoing.First(candidate => StringComparer.Ordinal.Equals(candidate.Id, edgeId));
                StepResult step = graph.Step(node, remaining, edge.Id, shortcutsOpen);
                if (!step.Accepted || step.NodeId == null)
                    throw new InvalidOperationException("A prevalidated edge no longer matches the current board.");
                node = step.NodeId;
                remaining = step.RemainingSteps;
                moves.Add(edge);
                edgeId = null;
            }

            string[] positions = state.Positions.ToArray();
            positions[state.ActiveSeat] = node;
            bool landed = remaining == 0;
            if (landed && state.TurnId == long.MaxValue)
                return null;
            long nextTurn = landed ? state.TurnId + 1 : state.TurnId;
            int nextSeat = landed ? (state.ActiveSeat + 1) % positions.Length : state.ActiveSeat;
            var next = new TurnState(state.Revision + 1, nextTurn, nextSeat, positions, remaining, random);
            return new TurnAdvance(next, moves.AsReadOnly(), dice, landed);
        }

        private BoardEdge MainEdge(string nodeId) => routes[nodeId].First(edge => edge.Kind == EdgeKind.Main);
    }
}
