// SPDX-License-Identifier: CC0-1.0
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using GP.Contracts;
using GP.Domain;
using GP.Session;

namespace GP.NetworkProof;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length != 2 || args[0] != "--bootstrap" || !Path.IsPathFullyQualified(args[1]))
        {
            Console.Error.WriteLine("Supply --bootstrap with a new absolute path in your private temporary directory.");
            return 2;
        }

        await using var host = await LocalRoomHost.StartAsync(0);
        await using (var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await JsonSerializer.SerializeAsync(output, new { url = host.BaseUri, credentials = host.Credentials });
        Console.WriteLine(host.BaseUri);
        await host.Application.WaitForShutdownAsync();
        return 0;
    }
}

public sealed class LocalRoomHost : IAsyncDisposable
{
    private const int MaxFrame = 2048;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly object gate = new();
    private readonly LocalSession session;
    private readonly Func<long> clock;
    private readonly Role[] roles = { new("a"), new("b"), new("spectator", seat: false) };
    private Task ticker = Task.CompletedTask;

    private LocalRoomHost(WebApplication application, LocalSession session, Func<long> clock)
    {
        Application = application;
        this.session = session;
        this.clock = clock;
    }

    public WebApplication Application { get; }
    public Uri BaseUri => new(Application.Urls.Single());
    public IReadOnlyDictionary<string, string> Credentials => roles.ToDictionary(role => role.Name,
        role => Convert.ToHexString(role.Credential));

    public static async Task<LocalRoomHost> StartAsync(int port, Func<long>? hostClock = null, byte[]? fixtureSeed = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, port);
            options.Limits.MaxConcurrentConnections = 16;
            options.Limits.MaxConcurrentUpgradedConnections = 8;
        });
        var app = builder.Build();
        var elapsed = Stopwatch.StartNew();
        Func<long> clock = hostClock ?? (() => elapsed.ElapsedMilliseconds);
        var session = new LocalSession(ReadBoard(), "match", "content", new[] { "a", "b" }, new[] { "02", "23" },
            true, fixtureSeed ?? RandomNumberGenerator.GetBytes(32), clock());
        var host = new LocalRoomHost(app, session, clock);

        app.UseWebSockets();
        app.MapGet("/", (HttpContext context) =>
        {
            if (!host.IsLocal(context)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; " +
                $"connect-src ws://{host.BaseUri.Authority}; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            return Results.File(Path.Combine(AppContext.BaseDirectory, "controller", "index.html"), "text/html; charset=utf-8");
        });
        app.MapGet("/ws", host.HandleSocket);
        await app.StartAsync();
        host.ticker = host.TickAsync(app.Lifetime.ApplicationStopping);
        return host;
    }

    public async ValueTask DisposeAsync()
    {
        await Application.StopAsync();
        await ticker;
        await Application.DisposeAsync();
    }

    private bool IsLocal(HttpContext context) => context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote) &&
        context.Request.Host.Value == BaseUri.Authority && !context.Request.QueryString.HasValue;

    private async Task HandleSocket(HttpContext context)
    {
        if (!IsLocal(context) || context.Request.Headers.Origin.Count != 1 ||
            context.Request.Headers.Origin[0] != BaseUri.GetLeftPart(UriPartial.Authority))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, Application.Lifetime.ApplicationStopping);
        Peer? peer = null;
        Task sender = Task.CompletedTask;
        try
        {
            using var authTimeout = CancellationTokenSource.CreateLinkedTokenSource(connection.Token);
            authTimeout.CancelAfter(TimeSpan.FromSeconds(3));
            byte[]? first = await ReadFrame(socket, authTimeout.Token);
            if (first == null) return;
            peer = Authenticate(first, connection);
            if (peer == null)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Authentication required", authTimeout.Token);
                return;
            }

            sender = SendFrames(socket, peer);
            while (await ReadFrame(socket, connection.Token) is { } request)
                HandleAction(peer, request);
        }
        catch (InvalidDataException)
        {
            // Invalid or oversized frames end this connection. Message contents are discarded.
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            if (peer != null)
            {
                lock (gate)
                {
                    peer.Role.Active = null;
                    peer.Role.DisconnectedAt = clock();
                }
                peer.Outbound.Writer.TryComplete();
                await sender;
            }
            if (socket.State == WebSocketState.CloseReceived)
            {
                using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, closeTimeout.Token); }
                catch (OperationCanceledException) { }
                catch (WebSocketException) { }
            }
        }
    }

    private Peer? Authenticate(byte[] bytes, CancellationTokenSource connection)
    {
        using var json = Parse(bytes);
        if (json == null) return null;
        JsonElement frame = json.RootElement;
        string? kind = String(frame, "kind");
        bool reconnect = kind == "RECONNECT";
        long lastRevision = 0;
        if (!Version(frame) || (kind != "AUTH" && !reconnect) ||
            !Fields(frame, reconnect ? new[] { "v", "kind", "credential", "lastRevision" } : new[] { "v", "kind", "credential" }) ||
            (reconnect && !Counter(frame, "lastRevision", out lastRevision)) ||
            String(frame, "credential") is not { Length: 64 } credential || !credential.All(Uri.IsHexDigit))
            return null;

        byte[] supplied = Convert.FromHexString(credential);
        Role? role = roles.SingleOrDefault(value => CryptographicOperations.FixedTimeEquals(value.Credential, supplied));
        if (role == null) return null;

        lock (gate)
        {
            long now = clock();
            PublicView current = session.GetView(null, now).Public;
            if (role.Active != null || role.HasConnected != reconnect ||
                (reconnect && (now - role.DisconnectedAt >= 120_000 || lastRevision > current.Revision)))
                return null;

            var peer = new Peer(role, connection);
            role.Active = peer;
            role.HasConnected = true;
            SendState(peer, now, Array.Empty<SessionEvent>());
            return peer;
        }
    }

    private void HandleAction(Peer peer, byte[] bytes)
    {
        using var json = Parse(bytes);
        lock (gate)
        {
            long now = clock();
            SessionView current = session.GetView(peer.Role.SeatId, now);
            JsonElement frame = json?.RootElement ?? default;
            string? actionId = String(frame, "actionId");
            if (!Id(actionId)) actionId = null;
            if (json == null || String(frame, "kind") != "ACTION")
                Reject(peer, actionId, "BAD_SCHEMA", current);
            else if (!Version(frame))
                Reject(peer, actionId, "BAD_VERSION", current);
            else if (!peer.Role.Seat)
                Reject(peer, actionId, "UNAUTHORIZED", current);
            else if (!TryAction(frame, actionId, out ActionEnvelope? action))
                Reject(peer, actionId, "BAD_SCHEMA", current);
            else
            {
                Reply reply = session.Submit(peer.Role.Name, action, now);
                if (!reply.Accepted)
                    Reject(peer, actionId, reply.Rejection.ToString(), current);
                else
                {
                    peer.Enqueue(new { v = 0, kind = "ACK", actionId, revision = Wire(reply.Revision) });
                    if (reply.Revision > current.Public.Revision)
                        Broadcast(now, reply.Events);
                }
            }
        }
    }

    private async Task TickAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
                lock (gate)
                {
                    long now = clock();
                    PublicView current = session.GetView(null, now).Public;
                    if (now >= current.DeadlineMs - LocalSession.SettlementMs)
                    {
                        Reply reply = session.Timeout(current.TurnId, current.Revision, now);
                        if (reply.Accepted) Broadcast(now, reply.Events);
                    }
                }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    private void Broadcast(long now, IReadOnlyList<SessionEvent> events)
    {
        foreach (Role role in roles)
            if (role.Active is { } peer) SendState(peer, now, events);
    }

    private void SendState(Peer peer, long now, IReadOnlyList<SessionEvent> events)
    {
        SessionView projection = session.GetView(peer.Role.SeatId, now);
        PublicView view = projection.Public;
        peer.Enqueue(new
        {
            v = 0, kind = "STATE", nowMs = Wire(now),
            view = new { view.MatchId, revision = Wire(view.Revision), turnId = Wire(view.TurnId), view.ActiveSeatId,
                phase = view.Phase.ToString(), view.RemainingSteps, deadlineMs = Wire(view.DeadlineMs), view.Seats },
            own = projection.Own is { } seat ? new { seat.SeatId, legalActions = Legal(seat) } : null,
            events = events.Select(item => new { item.Order, kind = item.Kind.ToString(), item.SeatId, item.NodeId, item.EdgeId,
                dice = item.Kind == EventKind.Rolled ? (int?)item.Dice : null })
        });
    }

    private static void Reject(Peer peer, string? actionId, string code, SessionView current) => peer.Enqueue(new
    {
        v = 0, kind = "REJECT", code, actionId, revision = Wire(current.Public.Revision), legalActions = Legal(current.Own)
    });

    private static object Legal(SeatView? own) => own?.LegalActions.Select(action => new
    {
        type = action.Type == ActionType.Roll ? "ROLL" : "CHOOSE_EDGE", action.EdgeId
    }).ToArray() ?? Array.Empty<object>();

    private static bool TryAction(JsonElement frame, string? actionId, out ActionEnvelope? action)
    {
        action = null;
        string? type = String(frame, "type");
        bool choice = type == "CHOOSE_EDGE";
        string[] names = { "v", "kind", "actionId", "turnId", "revision", "type" };
        string? edge = choice ? String(frame, "edgeId") : null;
        if (actionId == null || (type != "ROLL" && !choice) || (choice && !Id(edge)) ||
            !Fields(frame, choice ? names.Append("edgeId") : names) || !Counter(frame, "turnId", out long turn) ||
            !Counter(frame, "revision", out long revision)) return false;

        action = new ActionEnvelope(ActionEnvelope.CurrentVersion, actionId, turn, revision,
            choice ? ActionType.ChooseEdge : ActionType.Roll, edge);
        return true;
    }

    private static async Task<byte[]?> ReadFrame(WebSocket socket, CancellationToken token)
    {
        var bytes = new byte[MaxFrame + 1];
        int length = 0;
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(bytes.AsMemory(length), token);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            length += result.Count;
            if (result.MessageType != WebSocketMessageType.Text || length > MaxFrame)
                throw new InvalidDataException("Frame violates the wire size or text limit.");
        } while (!result.EndOfMessage);
        return bytes[..length];
    }

    private static async Task SendFrames(WebSocket socket, Peer peer)
    {
        try
        {
            await foreach (byte[] frame in peer.Outbound.Reader.ReadAllAsync(peer.Connection.Token))
                await socket.SendAsync(frame.AsMemory(), WebSocketMessageType.Text, true, peer.Connection.Token);
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { peer.Connection.Cancel(); }
    }

    private static BoardGraph ReadBoard()
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "board-v1.json")));
        var board = json.RootElement;
        IEnumerable<string> nodes = board.GetProperty("nodes").EnumerateArray().Select(node => node.GetString()!);
        IEnumerable<BoardEdge> edges = board.GetProperty("edges").EnumerateArray().Select(edge => new BoardEdge(
            String(edge, "id")!, String(edge, "from")!, String(edge, "to")!, String(edge, "kind") switch
            {
                "main" => EdgeKind.Main, "shortcut" => EdgeKind.Shortcut,
                _ => throw new InvalidDataException("Unknown board edge kind.")
            }));
        return new BoardGraph(nodes, edges);
    }

    private static JsonDocument? Parse(byte[] bytes)
    {
        try { return JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 8 }); }
        catch (JsonException) { return null; }
    }

    private static bool Fields(JsonElement frame, IEnumerable<string> expected) => frame.ValueKind == JsonValueKind.Object &&
        frame.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)
            .SequenceEqual(expected.Order(StringComparer.Ordinal), StringComparer.Ordinal);

    private static string? String(JsonElement frame, string name) => frame.ValueKind == JsonValueKind.Object &&
        frame.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Version(JsonElement frame) => frame.ValueKind == JsonValueKind.Object && frame.TryGetProperty("v", out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int version) && version == 0;

    private static bool Counter(JsonElement frame, string name, out long value) => long.TryParse(String(frame, name),
        NumberStyles.None, CultureInfo.InvariantCulture, out value) && Wire(value) == String(frame, name);

    private static string Wire(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool Id(string? value) => value is { Length: > 0 and <= 64 } &&
        value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.');

    private sealed class Role(string name, bool seat = true)
    {
        public string Name { get; } = name;
        public string? SeatId => Seat ? Name : null;
        public bool Seat { get; } = seat;
        public byte[] Credential { get; } = RandomNumberGenerator.GetBytes(32);
        public bool HasConnected;
        public long DisconnectedAt;
        public Peer? Active;
    }

    private sealed class Peer(Role role, CancellationTokenSource connection)
    {
        public Role Role { get; } = role;
        public CancellationTokenSource Connection { get; } = connection;
        public Channel<byte[]> Outbound { get; } = Channel.CreateBounded<byte[]>(32);

        public void Enqueue(object message)
        {
            if (!Outbound.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(message, Json)))
                Connection.Cancel();
        }
    }
}
