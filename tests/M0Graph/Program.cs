// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using GP.Domain;

internal static class Program
{
    private static int assertions;

    private static int Main()
    {
        (string Name, Action Run)[] cases =
        {
            (nameof(MainRing), MainRing),
            (nameof(Shortcuts), Shortcuts),
            (nameof(StepCounts), StepCounts),
            (nameof(Rejections), Rejections),
            (nameof(RepeatedInputs), RepeatedInputs),
            (nameof(InvalidGraph), InvalidGraph),
            (nameof(ImmutableGraphAndStableOrder), ImmutableGraphAndStableOrder),
            (nameof(OrdinalIdentity), OrdinalIdentity)
        };

        int passed = 0;
        foreach (var test in cases)
        {
            try
            {
                test.Run();
                passed++;
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"FAIL {test.Name}: {exception.GetType().Name}: {exception.Message}");
            }
        }

        Console.WriteLine($"{passed}/{cases.Length} cases passed; {assertions} assertions executed.");
        return passed == cases.Length ? 0 : 1;
    }

    private static BoardGraph LoadFixture()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "board-v1.json")));
        var root = fixture.RootElement;
        var nodes = root.GetProperty("nodes").EnumerateArray().Select(node => node.GetString()!);
        var edges = root.GetProperty("edges").EnumerateArray().Select(edge => new BoardEdge(
            edge.GetProperty("id").GetString()!,
            edge.GetProperty("from").GetString()!,
            edge.GetProperty("to").GetString()!,
            edge.GetProperty("kind").GetString() switch
            {
                "main" => EdgeKind.Main,
                "shortcut" => EdgeKind.Shortcut,
                var kind => throw new InvalidDataException($"Unknown fixture edge kind: {kind}")
            }));
        return new BoardGraph(nodes, edges);
    }

    private static void MainRing()
    {
        var graph = LoadFixture();
        Equal(24, graph.NodeIds.Count);
        Equal(27, graph.Edges.Count);
        for (int index = 0; index < 24; index++)
        {
            string from = index.ToString("D2", CultureInfo.InvariantCulture);
            string to = ((index + 1) % 24).ToString("D2", CultureInfo.InvariantCulture);
            string edgeId = $"e{from}_{to}";
            Equal(from, graph.NodeIds[index]);
            var main = graph.Edges.Single(edge => edge.FromNodeId == from && edge.Kind == EdgeKind.Main);
            Equal(edgeId, main.Id);
            Equal(to, main.ToNodeId);
            CheckStep(graph.Step(from, 2, edgeId, false), StepRejection.None, to, 1, false);
        }
    }

    private static void Shortcuts()
    {
        var graph = LoadFixture();
        foreach (var (from, to, mainTo) in new[] { ("03", "06", "04"), ("09", "12", "10"), ("15", "18", "16") })
        {
            string shortcutId = $"e{from}_{to}";
            var shortcut = graph.Edges.Single(edge => edge.Id == shortcutId);
            Equal(EdgeKind.Shortcut, shortcut.Kind);
            Equal(from, shortcut.FromNodeId);
            Equal(to, shortcut.ToNodeId);
            CheckStep(graph.Step(from, 2, shortcutId, true), StepRejection.None, to, 1, false);
            CheckStep(graph.Step(from, 2, shortcutId, false), StepRejection.ShortcutClosed, from, 2, false);
            CheckStep(graph.Step(from, 2, $"e{from}_{mainTo}", true), StepRejection.None, mainTo, 1, false);
        }
    }

    private static void StepCounts()
    {
        var graph = LoadFixture();
        CheckStep(graph.Step("23", 1, "e23_00", false), StepRejection.None, "00", 0, true);
        CheckStep(graph.Step("03", 1, "e03_06", true), StepRejection.None, "06", 0, true);
        CheckStep(graph.Step("00", int.MaxValue, "e00_01", false), StepRejection.None, "01", int.MaxValue - 1, false);
    }

    private static void Rejections()
    {
        var graph = LoadFixture();
        foreach (int steps in new[] { 0, -1, int.MinValue })
            CheckStep(graph.Step("00", steps, "e00_01", false), StepRejection.InvalidRemainingSteps, "00", steps, false);

        CheckStep(graph.Step("24", 3, "e00_01", false), StepRejection.UnknownNode, "24", 3, false);
        CheckStep(graph.Step(null, 3, "e00_01", false), StepRejection.UnknownNode, null, 3, false);
        CheckStep(graph.Step("00", 3, "missing", false), StepRejection.UnknownEdge, "00", 3, false);
        CheckStep(graph.Step("00", 3, null, false), StepRejection.UnknownEdge, "00", 3, false);
        CheckStep(graph.Step("00", 3, "E00_01", false), StepRejection.UnknownEdge, "00", 3, false);
        CheckStep(graph.Step("01", 3, "e00_01", true), StepRejection.EdgeNotOutgoing, "01", 3, false);
        CheckStep(graph.Step("12", 3, "e00_01", true), StepRejection.EdgeNotOutgoing, "12", 3, false);
        CheckStep(graph.Step("06", 3, "e03_06", false), StepRejection.EdgeNotOutgoing, "06", 3, false);
    }

    private static void RepeatedInputs()
    {
        var graph = LoadFixture();
        var first = graph.Step("09", 4, "e09_12", true);
        var rejected = graph.Step("09", 4, "e09_12", false);
        for (int repeat = 0; repeat < 3; repeat++)
        {
            CheckStep(graph.Step("09", 4, "e09_12", true), first.Rejection, first.NodeId, first.RemainingSteps, first.Arrived);
            CheckStep(graph.Step("09", 4, "e09_12", false), rejected.Rejection, rejected.NodeId, rejected.RemainingSteps, rejected.Arrived);
        }
    }

    private static void InvalidGraph()
    {
        var nodes = new[] { "00", "01" };
        var edge = new BoardEdge("e00_01", "00", "01", EdgeKind.Main);
        Throws<ArgumentException>(() => new BoardGraph(new[] { "00", "00" }, Array.Empty<BoardEdge>()));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { edge, edge }));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { new BoardEdge("x", "missing", "01", EdgeKind.Main) }));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { new BoardEdge("x", "00", "missing", EdgeKind.Shortcut) }));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { new BoardEdge(" ", "00", "01", EdgeKind.Main) }));
        Throws<ArgumentException>(() => new BoardGraph(new[] { "" }, Array.Empty<BoardEdge>()));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { new BoardEdge("x", "00", "01", (EdgeKind)99) }));
        Throws<ArgumentException>(() => new BoardGraph(nodes, new[] { default(BoardEdge) }));
        Throws<ArgumentNullException>(() => new BoardGraph(null!, new[] { edge }));
        Throws<ArgumentNullException>(() => new BoardGraph(nodes, null!));
    }

    private static void ImmutableGraphAndStableOrder()
    {
        var nodes = new[] { "01", "00" };
        var edges = new[]
        {
            new BoardEdge("z", "01", "00", EdgeKind.Main),
            new BoardEdge("a", "00", "01", EdgeKind.Main)
        };
        var graph = new BoardGraph(nodes, edges);

        Equal("01", nodes[0]);
        Equal("z", edges[0].Id);
        nodes[1] = "changed";
        edges[1] = new BoardEdge("changed", "00", "01", EdgeKind.Shortcut);
        Equal("00,01", string.Join(",", graph.NodeIds));
        Equal("a,z", string.Join(",", graph.Edges.Select(edge => edge.Id)));
        if (graph.NodeIds is IList<string> graphNodes)
            Throws<NotSupportedException>(() => graphNodes[0] = "changed");
        if (graph.Edges is IList<BoardEdge> graphEdges)
            Throws<NotSupportedException>(() => graphEdges[0] = edges[1]);
        CheckStep(graph.Step("00", 1, "a", false), StepRejection.None, "01", 0, true);
    }

    private static void OrdinalIdentity()
    {
        var graph = new BoardGraph(new[] { "a", "B", "A" }, new[]
        {
            new BoardEdge("e", "a", "A", EdgeKind.Main),
            new BoardEdge("E", "A", "B", EdgeKind.Main)
        });
        Equal("A,B,a", string.Join(",", graph.NodeIds));
        Equal("E,e", string.Join(",", graph.Edges.Select(edge => edge.Id)));
        CheckStep(graph.Step("a", 1, "e", false), StepRejection.None, "A", 0, true);
        CheckStep(graph.Step("A", 1, "e", false), StepRejection.EdgeNotOutgoing, "A", 1, false);
        CheckStep(graph.Step("A", 1, "E", false), StepRejection.None, "B", 0, true);
    }

    private static void CheckStep(StepResult result, StepRejection rejection, string? nodeId, int remainingSteps, bool arrived)
    {
        Equal(rejection, result.Rejection);
        Equal(rejection == StepRejection.None, result.Accepted);
        Equal(nodeId, result.NodeId);
        Equal(remainingSteps, result.RemainingSteps);
        Equal(arrived, result.Arrived);
    }

    private static void Equal<T>(T expected, T actual)
    {
        assertions++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected '{expected}'; actual '{actual}'.");
    }

    private static void Throws<TException>(Action action) where TException : Exception
    {
        assertions++;
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }
}
