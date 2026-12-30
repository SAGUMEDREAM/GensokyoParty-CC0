// SPDX-License-Identifier: CC0-1.0
#nullable enable
using System;
using System.Collections.Generic;

namespace GP.Domain
{
    public enum EdgeKind
    {
        Main,
        Shortcut
    }

    public enum StepRejection
    {
        InvalidRemainingSteps,
        None,
        UnknownNode,
        UnknownEdge,
        EdgeNotOutgoing,
        ShortcutClosed
    }

    public readonly struct BoardEdge
    {
        public BoardEdge(string id, string fromNodeId, string toNodeId, EdgeKind kind)
        {
            Id = id;
            FromNodeId = fromNodeId;
            ToNodeId = toNodeId;
            Kind = kind;
        }

        public string Id { get; }
        public string FromNodeId { get; }
        public string ToNodeId { get; }
        public EdgeKind Kind { get; }
    }

    public readonly struct StepResult
    {
        internal StepResult(string? nodeId, int remainingSteps, StepRejection rejection)
        {
            NodeId = nodeId;
            RemainingSteps = remainingSteps;
            Rejection = rejection;
        }

        public string? NodeId { get; }
        public int RemainingSteps { get; }
        public StepRejection Rejection { get; }
        public bool Accepted => Rejection == StepRejection.None;
        public bool Arrived => Accepted && RemainingSteps == 0;
    }

    public sealed class BoardGraph
    {
        private readonly HashSet<string> knownNodes = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, BoardEdge> edgesById = new Dictionary<string, BoardEdge>(StringComparer.Ordinal);

        public BoardGraph(IEnumerable<string> nodeIds, IEnumerable<BoardEdge> edges)
        {
            if (nodeIds == null)
                throw new ArgumentNullException(nameof(nodeIds));
            if (edges == null)
                throw new ArgumentNullException(nameof(edges));

            foreach (string id in nodeIds)
            {
                if (string.IsNullOrWhiteSpace(id))
                    throw new ArgumentException("A node ID is empty.", nameof(nodeIds));
                if (!knownNodes.Add(id))
                    throw new ArgumentException($"Duplicate node ID '{id}'.", nameof(nodeIds));
            }

            foreach (BoardEdge edge in edges)
            {
                if (string.IsNullOrWhiteSpace(edge.Id))
                    throw new ArgumentException("An edge ID is empty.", nameof(edges));
                if (!knownNodes.Contains(edge.FromNodeId) || !knownNodes.Contains(edge.ToNodeId))
                    throw new ArgumentException($"Edge '{edge.Id}' has an unknown endpoint.", nameof(edges));
                if (edge.Kind != EdgeKind.Main && edge.Kind != EdgeKind.Shortcut)
                    throw new ArgumentException($"Edge '{edge.Id}' has an unknown kind.", nameof(edges));
                if (!edgesById.TryAdd(edge.Id, edge))
                    throw new ArgumentException($"Duplicate edge ID '{edge.Id}'.", nameof(edges));
            }

            var sortedNodes = new List<string>(knownNodes);
            sortedNodes.Sort(StringComparer.Ordinal);
            NodeIds = sortedNodes.AsReadOnly();

            var sortedEdges = new List<BoardEdge>(edgesById.Values);
            sortedEdges.Sort((left, right) => StringComparer.Ordinal.Compare(left.Id, right.Id));
            Edges = sortedEdges.AsReadOnly();
        }

        public IReadOnlyList<string> NodeIds { get; }
        public IReadOnlyList<BoardEdge> Edges { get; }

        /// <summary>Consumes one step along the chosen outgoing edge. The caller resolves arrival.</summary>
        public StepResult Step(string? nodeId, int remainingSteps, string? edgeId, bool shortcutsOpen)
        {
            if (remainingSteps <= 0)
                return Reject(StepRejection.InvalidRemainingSteps);
            if (nodeId == null || !knownNodes.Contains(nodeId))
                return Reject(StepRejection.UnknownNode);
            if (edgeId == null || !edgesById.TryGetValue(edgeId, out BoardEdge edge))
                return Reject(StepRejection.UnknownEdge);
            if (!StringComparer.Ordinal.Equals(edge.FromNodeId, nodeId))
                return Reject(StepRejection.EdgeNotOutgoing);
            if (edge.Kind == EdgeKind.Shortcut && !shortcutsOpen)
                return Reject(StepRejection.ShortcutClosed);

            return new StepResult(edge.ToNodeId, remainingSteps - 1, StepRejection.None);

            StepResult Reject(StepRejection reason) => new StepResult(nodeId, remainingSteps, reason);
        }
    }
}
