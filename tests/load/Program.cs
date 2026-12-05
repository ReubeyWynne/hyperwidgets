// A load generator for Skirmish. Each simulated player has its own HTTP/2 connection, like one browser, and opens
// one live stream per tab. Players act at a fixed rate. Probe players attack on a timer, and every stream records how
// long the probe's march took to reach it, which is the fan-out lag of one change to every open page.
// Usage: dotnet run -c Release -- --players 14 --tabs 16 --duration 30 --pid <server pid>. load.sh starts a server and runs it.
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

var opt = Args.Parse(args);
var started = Stopwatch.StartNew();
double Now() => started.Elapsed.TotalMilliseconds;

var stats = new Stats();
var cts = new CancellationTokenSource();
var measuring = false;

HttpClient NewClient()
{
    var handler = new SocketsHttpHandler
    {
        EnableMultipleHttp2Connections = true,
        PooledConnectionLifetime = Timeout.InfiniteTimeSpan,
        AutomaticDecompression = DecompressionMethods.None,
        SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
    };
    var client = new HttpClient(handler) { BaseAddress = new Uri(opt.Url), Timeout = TimeSpan.FromSeconds(60) };
    client.DefaultRequestVersion = HttpVersion.Version20;
    client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact;
    client.DefaultRequestHeaders.Add("Datastar-Request", "true");
    return client;
}

async Task<string?> Join(HttpClient client, string name)
{
    var alliances = new[] { "ASH", "TID", "OAK", "SUN" };
    using var content = new StringContent($"{{\"name\":\"{name}\",\"alliance\":\"{alliances[Random.Shared.Next(4)]}\"}}", Encoding.UTF8, "application/json");
    using var response = await client.PostAsync("/join", content);
    if (!response.IsSuccessStatusCode) return null;
    var body = await response.Content.ReadAsStringAsync();
    var m = Regex.Match(body, @"/play/([0-9a-f]+)");
    return m.Success ? m.Groups[1].Value : null;
}

// Join every player first, then read the town ids from one page.
var players = new List<(HttpClient Client, string Token)>();
for (var i = 0; i < opt.Players + opt.Probes; i++)
{
    var client = NewClient();
    var token = await Join(client, $"load{i}");
    if (token is null) { Console.Error.WriteLine($"join failed at player {i}: the kingdom is full"); break; }
    players.Add((client, token));
}
if (players.Count <= opt.Probes) { Console.Error.WriteLine("not enough players"); return 1; }

var firstPage = await players[0].Client.GetStringAsync($"/play/{players[0].Token}");
var townIds = Regex.Matches(firstPage, @"id=""town-(\d+)""").Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToArray();
Console.Error.WriteLine($"joined {players.Count} players; {townIds.Length} towns on the map; page {firstPage.Length / 1024} KB");

var probePlayers = players.Take(opt.Probes).ToList();
var loadPlayers = players.Skip(opt.Probes).ToList();
var probeTowns = new Dictionary<string, int>();
foreach (var (client, token) in probePlayers)
{
    var page = await client.GetStringAsync($"/play/{token}");
    // The map marks the player's own town with the class "own".
    var m = Regex.Match(page, @"<button id=""town-(\d+)""[^>]*class=""[^""]*\bown\b");
    probeTowns[token] = m.Success ? int.Parse(m.Groups[1].Value) : -1;
}

var allSeen = new List<Dictionary<int, double>>();
var probes = new List<(int March, double T0)>();
// The newest march of its own that each probe's stream has shown. An attack's response holds only the side panel,
// so a probe learns the id of the march that it sent from its own stream.
var probeMine = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();

async Task Stream(HttpClient client, string token, int tab)
{
    var sw = Stopwatch.StartNew();
    var live = $"/play/{token}/live";
    using (var page = await client.GetAsync($"/play/{token}", cts.Token))
    {
        var bytes = await page.Content.ReadAsByteArrayAsync(cts.Token);
        if (measuring) { stats.Add("page GET", sw.Elapsed.TotalMilliseconds); stats.AddBytes("page GET", bytes.Length); }
        // A page that names the revision it shows opens its stream from there, as the browser does.
        if (Regex.Match(Encoding.UTF8.GetString(bytes), @"/live\?since=(\d+)") is { Success: true } since) live += "?since=" + since.Groups[1].Value;
    }
    using var request = new HttpRequestMessage(HttpMethod.Get, live);
    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
    response.EnsureSuccessStatusCode();
    Interlocked.Increment(ref stats.OpenStreams);
    await using var body = await response.Content.ReadAsStreamAsync(cts.Token);
    var buffer = new byte[256 * 1024];
    var filled = 0;
    var seen = new Dictionary<int, double>();
    lock (allSeen) allSeen.Add(seen);
    var signalsEvent = "event: datastar-patch-signals"u8.ToArray();
    try
    {
        while (!cts.IsCancellationRequested)
        {
            if (filled == buffer.Length) Array.Resize(ref buffer, buffer.Length * 2);
            var read = await body.ReadAsync(buffer.AsMemory(filled), cts.Token);
            if (read == 0) break;
            var now = Now();
            filled += read;
            if (measuring) Interlocked.Add(ref stats.StreamBytes, read);
            var start = 0;
            while (true)
            {
                var end = buffer.AsSpan(start, filled - start).IndexOf("\n\n"u8);
                if (end < 0) break;
                var ev = buffer.AsSpan(start, end);
                start += end + 2;
                if (!measuring) continue;
                Interlocked.Increment(ref stats.StreamEvents);
                // The meter's signals patch ends each render that sent something, so it counts the updates.
                if (ev.StartsWith(signalsEvent))
                {
                    if (ev.IndexOf("\"_meter\""u8) >= 0) Interlocked.Increment(ref stats.StreamUpdates);
                    else stats.AddPart(ev, "(signals)");
                }
                else stats.AddPart(ev);
                if (ev.IndexOf("march-dot-"u8) >= 0)
                {
                    // Note when each march first reaches this stream, to match against the probes' marches later.
                    var rest = ev;
                    while (rest.IndexOf("march-dot-"u8) is var at and >= 0)
                    {
                        rest = rest[(at + 10)..];
                        var n = 0; var id = 0;
                        while (n < rest.Length && rest[n] is >= (byte)'0' and <= (byte)'9') id = id * 10 + rest[n++] - '0';
                        seen.TryAdd(id, now);
                    }
                    if (probeTowns.ContainsKey(token))
                        foreach (Match m in Regex.Matches(Encoding.UTF8.GetString(ev), @"march-dot-(\d+)"" class=""[^""]*march-dot mine"))
                            probeMine.AddOrUpdate(token, int.Parse(m.Groups[1].Value), (_, old) => Math.Max(old, int.Parse(m.Groups[1].Value)));
                }
            }
            if (start > 0)
            {
                buffer.AsSpan(start, filled - start).CopyTo(buffer);
                filled -= start;
            }
        }
    }
    catch (OperationCanceledException) { }
    catch (Exception e) when (!cts.IsCancellationRequested) { Interlocked.Increment(ref stats.StreamErrors); Console.Error.WriteLine($"stream: {e.GetType().Name} {e.Message}"); }
    finally { Interlocked.Decrement(ref stats.OpenStreams); }
}

async Task<string?> Post(HttpClient client, string kind, string url)
{
    var sw = Stopwatch.StartNew();
    try
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(url, content, cts.Token);
        var body = await response.Content.ReadAsStringAsync(cts.Token);
        if (measuring)
        {
            stats.Add(kind, sw.Elapsed.TotalMilliseconds);
            stats.AddBytes(kind, body.Length);
            if (!response.IsSuccessStatusCode) Interlocked.Increment(ref stats.ActionErrors);
        }
        return body;
    }
    catch (OperationCanceledException) { return null; }
    catch (Exception e) { Interlocked.Increment(ref stats.ActionErrors); Console.Error.WriteLine($"post: {e.Message}"); return null; }
}

async Task Act(HttpClient client, string token)
{
    if (opt.Rate <= 0) return;
    var random = new Random();
    var plans = new List<int>();
    await Task.Delay(random.Next((int)(1000 / opt.Rate)), cts.Token);
    var next = Now();
    while (!cts.IsCancellationRequested)
    {
        // Poisson arrivals at the given rate, so the load is open and doesn't slow down when the server does.
        next += -Math.Log(1 - random.NextDouble()) * 1000 / opt.Rate;
        var wait = next - Now();
        if (wait > 0) await Task.Delay(TimeSpan.FromMilliseconds(wait), cts.Token).ContinueWith(_ => { });
        if (cts.IsCancellationRequested) break;
        var target = townIds[random.Next(townIds.Length)];
        var roll = random.NextDouble();
        string? body;
        if (roll < 0.55) body = await Post(client, "select", $"/play/{token}/select/{target}");
        else if (roll < 0.75) body = await Post(client, "attack", $"/play/{token}/attack/{target}/{10 + random.Next(30)}");
        else if (roll < 0.85) body = await Post(client, "plan propose", $"/play/{token}/plans/propose/{target}");
        else if (plans.Count > 0)
            body = await Post(client, "plan pledge", $"/play/{token}/plans/{plans[random.Next(plans.Count)]}/pledge/{10 + random.Next(20)}");
        else body = await Post(client, "select", $"/play/{token}/select/{target}");
        if (body is null) continue;
        foreach (Match m in Regex.Matches(body, @"/plans/(\d+)/pledge"))
        {
            var id = int.Parse(m.Groups[1].Value);
            if (!plans.Contains(id)) plans.Add(id);
        }
    }
}

async Task Probes()
{
    var i = 0;
    long seq = 0;
    while (!cts.IsCancellationRequested)
    {
        await Task.Delay(opt.ProbeEveryMs, cts.Token).ContinueWith(_ => { });
        if (cts.IsCancellationRequested || !measuring) continue;
        var (client, token) = probePlayers[i++ % probePlayers.Count];
        var own = probeTowns[token];
        var target = townIds.Where(t => t != own).OrderBy(_ => Random.Shared.Next()).First();
        var sent = Now();
        var before = probeMine.GetValueOrDefault(token);
        var body = await Post(client, "probe attack", $"/play/{token}/attack/{target}/5");
        if (body is null) continue;
        // The probe's own stream shows the new march. Its id is the newest of the probe's own marches.
        for (var wait = 0; wait < 400 && probeMine.GetValueOrDefault(token) <= before; wait++) await Task.Delay(5);
        if (probeMine.GetValueOrDefault(token) is var march and > 0 && march > before) lock (probes) probes.Add((march, sent));
    }
}

var tasks = new List<Task>();
foreach (var (client, token) in probePlayers) tasks.Add(Task.Run(() => Stream(client, token, 0)));
foreach (var (client, token) in loadPlayers)
{
    for (var t = 0; t < opt.Tabs; t++)
    {
        var tab = t;
        tasks.Add(Task.Run(() => Stream(client, token, tab)));
        if (opt.RampMs > 0) await Task.Delay(opt.RampMs);
    }
    tasks.Add(Task.Run(() => Act(client, token)));
}
tasks.Add(Task.Run(Probes));

await Task.Delay(TimeSpan.FromSeconds(opt.Warmup));
var server = opt.ServerPid > 0 ? new ProcSampler(opt.ServerPid) : null;
var self = new ProcSampler(Environment.ProcessId);
measuring = true;
var t0 = Now();
server?.Start();
self.Start();
await Task.Delay(TimeSpan.FromSeconds(opt.Duration));
measuring = false;
var seconds = (Now() - t0) / 1000;
server?.Stop();
self.Stop();
var openAtEnd = stats.OpenStreams;
var missing = 0;
lock (allSeen)
    foreach (var (march, sentAt) in probes.Where(p => p.T0 < Now() - 3000))
        foreach (var seen in allSeen)
            if (seen.TryGetValue(march, out var at)) stats.Add("fan-out lag", at - sentAt); else missing++;
Console.Error.WriteLine($"probes {probes.Count}, missing deliveries {missing}");
cts.Cancel();
await Task.WhenAny(Task.WhenAll(tasks), Task.Delay(5000));

stats.Report(opt, seconds, players.Count, townIds.Length, openAtEnd, server, self);
return 0;


sealed class Stats
{
    public long StreamBytes, StreamEvents, StreamUpdates, StreamErrors, ActionErrors;
    public int OpenStreams;
    private readonly Dictionary<string, List<double>> samples = [];
    private readonly Dictionary<string, long> bytes = [];

    public void Add(string kind, double ms)
    {
        lock (samples)
        {
            if (!samples.TryGetValue(kind, out var list)) samples[kind] = list = [];
            list.Add(ms);
        }
    }

    private readonly Dictionary<string, (long Count, long Bytes)> parts = [];

    /// <summary>Counts an element patch under its first id, with digits taken out, so that "town-12" counts as "town-".</summary>
    public void AddPart(ReadOnlySpan<byte> ev, string? fixedName = null)
    {
        var at = fixedName is null ? ev.IndexOf("id=\""u8) : -1;
        var name = fixedName ?? "(removal)";
        if (at >= 0)
        {
            var rest = ev[(at + 4)..];
            var end = rest.IndexOf((byte)'"');
            name = Regex.Replace(Encoding.UTF8.GetString(rest[..Math.Max(0, end)]), @"\d+", "");
        }
        lock (parts)
        {
            var (c, b) = parts.GetValueOrDefault(name);
            parts[name] = (c + 1, b + ev.Length);
        }
    }

    public void AddBytes(string kind, long n)
    {
        lock (samples) bytes[kind] = bytes.GetValueOrDefault(kind) + n;
    }

    static double P(List<double> sorted, double q) => sorted.Count == 0 ? double.NaN : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];

    public void Report(Args opt, double seconds, int players, int towns, int open, ProcSampler? server, ProcSampler self)
    {
        Console.WriteLine($"== {opt.Label}: {players} players ({opt.Probes} probes), {opt.Tabs} tabs each, {open} streams open, {towns} towns, {opt.Rate}/s actions per player, {seconds:F0} s");
        var updates = Math.Max(1, StreamUpdates);
        Console.WriteLine($"streams: {StreamUpdates / seconds:F0} updates/s, {StreamEvents / seconds:F0} events/s, {StreamBytes / seconds / 1048576:F1} MB/s, {StreamBytes / updates / 1024.0:F1} KB per update, {StreamUpdates / seconds / Math.Max(1, open):F2} updates/s per stream, errors {StreamErrors}");
        lock (samples)
            foreach (var (kind, list) in samples.OrderBy(k => k.Key))
            {
                list.Sort();
                var kb = bytes.TryGetValue(kind, out var b) ? $" {b / (double)list.Count / 1024:F1} KB" : "";
                Console.WriteLine($"  {kind,-14} n={list.Count,-6} {list.Count / seconds,7:F1}/s  p50={P(list, .5),7:F1}  p95={P(list, .95),7:F1}  p99={P(list, .99),7:F1}  max={list[^1],7:F1} ms{kb}");
            }
        Console.WriteLine($"  action errors {ActionErrors}");
        lock (parts)
            Console.WriteLine("  stream bytes by element: " + string.Join(", ", parts.OrderByDescending(p => p.Value.Bytes).Take(12)
                .Select(p => $"{p.Key} {p.Value.Bytes / seconds / 1024:F0} KB/s ({p.Value.Count / seconds:F0}/s)")));
        if (server is not null) Console.WriteLine($"server: CPU {server.CpuPercent:F0}% (of one core), RSS avg {server.AvgRssMb:F0} MB, peak {server.PeakRssMb:F0} MB");
        Console.WriteLine($"loadgen: CPU {self.CpuPercent:F0}%");
    }
}

sealed class ProcSampler(int pid)
{
    private double cpu0, t0, cpu1, t1;
    private readonly List<double> rss = [];
    private Timer? timer;

    static double Cpu(int pid)
    {
        var parts = File.ReadAllText($"/proc/{pid}/stat").Split(')')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (double.Parse(parts[11]) + double.Parse(parts[12])) / 100.0; // clock ticks at 100 Hz
    }

    static double Rss(int pid) =>
        double.Parse(File.ReadAllLines($"/proc/{pid}/status").First(l => l.StartsWith("VmRSS")).Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]) / 1024;

    public void Start()
    {
        cpu0 = Cpu(pid); t0 = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        timer = new Timer(_ => { lock (rss) rss.Add(Rss(pid)); }, null, 0, 500);
    }

    public void Stop()
    {
        timer?.Dispose();
        cpu1 = Cpu(pid); t1 = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    }

    public double CpuPercent => (cpu1 - cpu0) / (t1 - t0) * 100;
    public double AvgRssMb => rss.Count == 0 ? 0 : rss.Average();
    public double PeakRssMb => rss.Count == 0 ? 0 : rss.Max();
}

sealed class Args
{
    public string Url = "https://localhost:5090";
    public string Label = "run";
    public int Players = 10, Tabs = 1, Probes = 2, Duration = 30, Warmup = 8, ServerPid, ProbeEveryMs = 2000, RampMs = 0;
    public double Rate = 0.5;

    public static Args Parse(string[] args)
    {
        var a = new Args();
        for (var i = 0; i < args.Length; i += 2)
        {
            var v = args[i + 1];
            switch (args[i])
            {
                case "--url": a.Url = v; break;
                case "--label": a.Label = v; break;
                case "--players": a.Players = int.Parse(v); break;
                case "--tabs": a.Tabs = int.Parse(v); break;
                case "--probes": a.Probes = int.Parse(v); break;
                case "--duration": a.Duration = int.Parse(v); break;
                case "--warmup": a.Warmup = int.Parse(v); break;
                case "--pid": a.ServerPid = int.Parse(v); break;
                case "--rate": a.Rate = double.Parse(v); break;
                case "--probe-every": a.ProbeEveryMs = int.Parse(v); break;
                case "--ramp-ms": a.RampMs = int.Parse(v); break;
                default: throw new ArgumentException(args[i]);
            }
        }
        return a;
    }
}
