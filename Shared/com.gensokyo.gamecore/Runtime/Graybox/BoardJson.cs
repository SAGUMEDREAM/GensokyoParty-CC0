// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using GP.Domain;
using UnityEngine;

namespace GP.Graybox
{
    public static class BoardJson
    {
        public static BoardGraph Read(TextAsset source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            var fixture = JsonUtility.FromJson<BoardData>(source.text);
            return new BoardGraph(fixture.nodes, fixture.edges.Select(edge => new BoardEdge(edge.id, edge.from,
                edge.to, edge.kind switch
                {
                    "main" => EdgeKind.Main,
                    "shortcut" => EdgeKind.Shortcut,
                    _ => throw new FormatException($"Unknown edge kind: {edge.kind}")
                })));
        }

        [Serializable]
        private sealed class BoardData
        {
            public string[] nodes = Array.Empty<string>();
            public EdgeData[] edges = Array.Empty<EdgeData>();
        }

        [Serializable]
        private sealed class EdgeData
        {
            public string id = "";
            public string from = "";
            public string to = "";
            public string kind = "";
        }
    }
}
