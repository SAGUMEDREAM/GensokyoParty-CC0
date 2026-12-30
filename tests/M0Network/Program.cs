// SPDX-License-Identifier: CC0-1.0
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GP.NetworkProof;

long time = 100;
byte[] seed = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
await using var host = await LocalRoomHost.StartAsync(0, () => Interlocked.Read(ref time), seed);
var address = new UriBuilder(host.BaseUri) { Scheme = "ws", Path = "/ws" }.Uri;
string origin = host.BaseUri.GetLeftPart(UriPartial.Authority);
int assertions = 0;

try
{
using (var foreign = new ClientWebSocket())
{
    foreign.Options.SetRequestHeader("Origin", "http://127.0.0.1:1");
    foreign.Options.CollectHttpResponseDetails = true;
    try { await foreign.ConnectAsync(address, CancellationToken.None); }
    catch (WebSocketException) { }
    Check(foreign.HttpStatusCode == HttpStatusCode.Forbidden, "foreign origin rejected before upgrade");
}

using (var http = new HttpClient())
{
    string html = await http.GetStringAsync(host.BaseUri);
    Check(html.Contains("new WebSocket", StringComparison.Ordinal) && !html.Contains(".wasm", StringComparison.Ordinal),
        "lightweight controller served over HTTP");
}

using (var wrong = await Connect())
{
    await Send(wrong, new { v = 0, kind = "AUTH", credential = new string('0', 64) });
    Check(await Closed(wrong), "wrong credential receives no state");
}

using (var unauthenticated = await Connect())
{
    await Send(unauthenticated, new { v = 0, kind = "ACTION", actionId = "r", turnId = "1", revision = "0", type = "ROLL" });
    Check(await Closed(unauthenticated), "unauthenticated ACTION receives no state");
}

using (var oversize = await Connect())
{
    await oversize.SendAsync(new ArraySegment<byte>(new byte[1024]), WebSocketMessageType.Text, false, CancellationToken.None);
    await oversize.SendAsync(new ArraySegment<byte>(new byte[1025]), WebSocketMessageType.Text, true, CancellationToken.None);
    Check(await Closed(oversize), "fragmented cumulative size rejected");
}

using var a = await Connect();
using var b = await Connect();
using var spectator = await Connect();
var a0 = await Auth(a, "a");
var b0 = await Auth(b, "b");
var s0 = await Auth(spectator, "spectator");
Check(a0.GetProperty("own").GetProperty("seatId").GetString() == "a", "seat a private view");
Check(a0.GetProperty("view").GetProperty("revision").GetString() == "0", "bad auth and frames kept original state");
Check(b0.GetProperty("own").GetProperty("legalActions").GetArrayLength() == 0, "inactive seat legal actions hidden");
Check(!s0.TryGetProperty("own", out _), "spectator has public view only");
Check(!s0.GetRawText().Contains("rng", StringComparison.OrdinalIgnoreCase), "no authority random data");

Interlocked.Exchange(ref time, 200);
var roll = new { v = 0, kind = "ACTION", actionId = "r", turnId = "1", revision = "0", type = "ROLL" };
await Send(spectator, roll);
Check((await Receive(spectator, "REJECT")).GetProperty("code").GetString() == "UNAUTHORIZED", "spectator cannot act");
await Send(b, roll);
Check((await Receive(b, "REJECT")).GetProperty("code").GetString() == "WrongSeat", "transport binds seat b");
await Send(a, new { v = 0, kind = "ACTION", actionId = "r", turnId = "1", revision = "0", type = "ROLL", dice = 6 });
Check((await Receive(a, "REJECT")).GetProperty("code").GetString() == "BAD_SCHEMA", "authority fields rejected");
await a.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"v\":0,\"kind\":\"ACTION\",\"actionId\":\"x\",\"actionId\":\"r\",\"turnId\":\"1\",\"revision\":\"0\",\"type\":\"ROLL\"}")),
    WebSocketMessageType.Text, true, CancellationToken.None);
Check((await Receive(a, "REJECT")).GetProperty("code").GetString() == "BAD_SCHEMA", "duplicate JSON key rejected");
await Send(a, roll);
Check((await Receive(a, "ACK")).GetProperty("revision").GetString() == "1", "first ACK");
var s1 = await Receive(spectator, "STATE");
Check(s1.GetProperty("events")[0].GetProperty("dice").GetInt32() == 4, "authoritative fixed roll");
Check(s1.GetProperty("view").GetProperty("deadlineMs").GetString() == s0.GetProperty("view").GetProperty("deadlineMs").GetString(),
    "route choice revision preserves deadline");
await Receive(b, "STATE");
await Receive(a, "STATE");

await Send(a, roll);
Check((await Receive(a, "ACK")).GetProperty("revision").GetString() == "1", "same old ACK");
var choose = new { v = 0, kind = "ACTION", actionId = "c", turnId = "1", revision = "1", type = "CHOOSE_EDGE", edgeId = "e03_06" };
await Send(a, new { v = 0, kind = "ACTION", actionId = "r", turnId = "1", revision = "1", type = "CHOOSE_EDGE", edgeId = "e03_06" });
Check((await Receive(a, "REJECT")).GetProperty("code").GetString() == "ActionIdConflict", "same id and changed request rejected");

await a.CloseAsync(WebSocketCloseStatus.NormalClosure, "client reconnect", CancellationToken.None);
using var reconnected = await Connect();
var recovered = await Auth(reconnected, "a", reconnect: true);
Check(recovered.GetProperty("view").GetProperty("revision").GetString() == "1", "reconnect current state");
Check(recovered.GetProperty("events").GetArrayLength() == 0, "no stale animations on reconnect");
Interlocked.Exchange(ref time, 400);
await Send(reconnected, choose);
Check((await Receive(reconnected, "ACK")).GetProperty("revision").GetString() == "2", "choice ACK");
var s2 = await Receive(spectator, "STATE");
Check(s2.GetProperty("view").GetProperty("revision").GetString() == "2", "spectator sees no duplicate event delivery");
await Receive(b, "STATE");
await Receive(reconnected, "STATE");

Interlocked.Exchange(ref time, 28_400);
var s3 = await Receive(spectator, "STATE");
Check(s3.GetProperty("view").GetProperty("revision").GetString() == "3", "current revision timeout applied");
var events = s3.GetProperty("events").EnumerateArray().ToArray();
Check(events.Count(e => e.GetProperty("kind").GetString() == "Landed") == 1, "automatic settle lands once");
string eventSequence = string.Join("|", events.Select(e => $"{e.GetProperty("kind").GetString()}:{e.GetProperty("nodeId").GetString()}"));
string eventDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(eventSequence))).ToLowerInvariant();
Check(eventSequence == "Rolled:23|Moved:00|Moved:01|Landed:01|TurnStarted:08", "fixed shared timeout event sequence");
Check(eventDigest == "ed0df36f1969f46d25eefac6eaf5f32114efd61287a68ae810e681641922fb80", "independent public event digest");
Console.WriteLine($"PASS wire-v0 loopback, revision 3, {assertions} assertions, timeout SHA-256 {eventDigest}");
return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    assertions++;
}

async Task<ClientWebSocket> Connect()
{
    var socket = new ClientWebSocket();
    socket.Options.SetRequestHeader("Origin", origin);
    await socket.ConnectAsync(address, CancellationToken.None);
    return socket;
}

async Task<JsonElement> Auth(ClientWebSocket ws, string role, bool reconnect = false)
{
    if (reconnect)
        await Send(ws, new { v = 0, kind = "RECONNECT", credential = host.Credentials[role], lastRevision = "0" });
    else
        await Send(ws, new { v = 0, kind = "AUTH", credential = host.Credentials[role] });
    return await Receive(ws, "STATE");
}

static Task Send(ClientWebSocket ws, object value) => ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(value),
    WebSocketMessageType.Text, true, CancellationToken.None);

static async Task<bool> Closed(ClientWebSocket ws)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    try
    {
        return (await ws.ReceiveAsync(new ArraySegment<byte>(new byte[32]), deadline.Token)).MessageType == WebSocketMessageType.Close;
    }
    catch (WebSocketException) { return true; }
}

async Task<JsonElement> Receive(ClientWebSocket ws, string expected)
{
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    var buffer = new byte[16_384];
    using var stream = new MemoryStream();
    WebSocketReceiveResult result;
    do
    {
        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token);
        Check(result.MessageType == WebSocketMessageType.Text, "received text frame");
        stream.Write(buffer, 0, result.Count);
    } while (!result.EndOfMessage);
    using var parsed = JsonDocument.Parse(stream.ToArray());
    var frame = parsed.RootElement.Clone();
    Check(frame.GetProperty("kind").GetString() == expected, $"expected {expected}, got {frame.GetProperty("kind").GetString()}");
    return frame;
}
