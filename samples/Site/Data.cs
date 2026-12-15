using System.Text.Json.Serialization;

namespace Site;

public sealed record SiteOrigin(Uri Value)
{
    public string Url(string path) => new Uri(Value, path).AbsoluteUri;
}

[SignalName("_preview")]
public sealed class PreviewCardSignals : ClientSignals
{
    public bool Highlight { get; set; }
    public double Scale { get; set; } = 1.0;
    public int Clicks { get; set; }
}

public sealed class TileCounter : ClientSignals
{
    public int Count { get; set; }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(PreviewCardSignals))]
[JsonSerializable(typeof(TileCounter))]
[JsonSerializable(typeof(string))]
public sealed partial class SiteJson : JsonSerializerContext;

public sealed record ReleaseRow(string Version, string Channel, string Summary, Status Status, string StatusText, int SizeKb);

public static class ReleaseCatalog
{
    public static IReadOnlyList<ReleaseRow> Samples { get; } =
    [
        new("0.1.0-preview.1", "Preview", "Native table markup in DataList and RawTable", Status.Success, "Ready", 184),
        new("0.1.0-alpha.4", "Archive", "Form controls, validation and sticky columns", Status.Success, "Shipped", 179),
        new("0.1.0-alpha.3", "Archive", "Element-scoped view transitions and CSRF token mode", Status.Success, "Shipped", 174),
        new("0.1.0-alpha.2", "Archive", "Reusable Region endpoints and client queueing", Status.Warning, "Superseded", 168),
        new("0.1.0-alpha.1", "Archive", "Compiled UTF-8 templates and typed routes", Status.Neutral, "Baseline", 159),
    ];
}

public sealed class PlaygroundStore
{
    private int count = 3;

    public int Count => Volatile.Read(ref count);

    public int Add(int delta) => Interlocked.Add(ref count, delta);

    public int Reset() => Interlocked.Exchange(ref count, 0);
}

public sealed record DemoTodo(int Id, string Title, bool Done);

public sealed class TodosDemoStore
{
    private const int MaxItems = 14;
    private readonly Lock gate = new();
    private readonly List<DemoTodo> items = Seed();
    private int nextId = 4;

    private static List<DemoTodo> Seed() =>
    [
        new(1, "Keep HTML semantic across widths", true),
        new(2, "Compile partial components to UTF-8 templates", false),
        new(3, "Patch keyed list edits over HTTP/2", false),
    ];

    public IReadOnlyList<DemoTodo> All()
    {
        lock (gate) return [.. items];
    }

    public DemoTodo? Add(string title, out bool wasEmpty)
    {
        lock (gate)
        {
            if (items.Count >= MaxItems)
            {
                wasEmpty = false;
                return null;
            }
            wasEmpty = items.Count == 0;
            var item = new DemoTodo(nextId++, title, false);
            items.Add(item);
            return item;
        }
    }

    public DemoTodo? Toggle(int id)
    {
        lock (gate)
        {
            var index = items.FindIndex(t => t.Id == id);
            if (index < 0) return null;
            var updated = items[index] with { Done = !items[index].Done };
            items[index] = updated;
            return updated;
        }
    }

    public bool Remove(int id)
    {
        lock (gate) return items.RemoveAll(t => t.Id == id) != 0;
    }

    public IReadOnlyList<DemoTodo> Reset()
    {
        lock (gate)
        {
            items.Clear();
            items.AddRange(Seed());
            nextId = 4;
            return [.. items];
        }
    }
}

public abstract record StreamJobStatus
{
    public sealed record Running(int Percent) : StreamJobStatus;
    public sealed record Completed(int Rows) : StreamJobStatus;
    public sealed record Cancelled(int Percent) : StreamJobStatus;
}

public sealed class StreamJob(string id)
{
    private readonly Lock gate = new();
    private TaskCompletionSource changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public string Id { get; } = id;
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;
    public StreamJobStatus Status { get; private set; } = new StreamJobStatus.Running(0);
    public bool IsRunning => Status is StreamJobStatus.Running;

    internal CancellationTokenSource Cancellation { get; } = new();
    internal Task Work { get; set; } = Task.CompletedTask;

    internal void Set(StreamJobStatus status)
    {
        TaskCompletionSource previous;
        lock (gate)
        {
            Status = status;
            previous = changed;
            changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        previous.TrySetResult();
    }

    public async IAsyncEnumerable<StreamJobStatus> Watch([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        while (true)
        {
            StreamJobStatus current;
            Task next;
            lock (gate)
            {
                current = Status;
                next = changed.Task;
            }

            yield return current;
            if (current is not StreamJobStatus.Running) yield break;
            await next.WaitAsync(ct);
        }
    }
}

public sealed class StreamJobs
{
    private const int MaxJobs = 48;
    private readonly Lock gate = new();
    private readonly Dictionary<string, StreamJob> jobs = [];
    private readonly Queue<string> order = [];

    public StreamJob? Find(string id)
    {
        lock (gate) return jobs.GetValueOrDefault(id);
    }

    public StreamJob Start()
    {
        lock (gate)
        {
            PruneLocked();
            var id = Guid.NewGuid().ToString("N")[..10];
            var job = new StreamJob(id);
            jobs[id] = job;
            order.Enqueue(id);
            job.Work = Task.Run(() => RunAsync(job));
            return job;
        }
    }

    public async Task<StreamJob?> CancelAsync(string id)
    {
        var job = Find(id);
        if (job is null) return null;
        await job.Cancellation.CancelAsync();
        await job.Work;
        return job;
    }

    private void PruneLocked()
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-10);
        while (order.Count >= MaxJobs && order.TryDequeue(out var oldest))
        {
            if (jobs.TryGetValue(oldest, out var candidate) && !candidate.IsRunning)
                jobs.Remove(oldest);
            else if (jobs.TryGetValue(oldest, out var running) && running.CreatedAt < cutoff)
            {
                running.Cancellation.Cancel();
                jobs.Remove(oldest);
            }
            else if (jobs.ContainsKey(oldest))
            {
                order.Enqueue(oldest);
                break;
            }
        }
    }

    private static async Task RunAsync(StreamJob job)
    {
        var percent = 0;
        try
        {
            while (percent < 100)
            {
                await Task.Delay(40, job.Cancellation.Token);
                percent += 2;
                job.Set(new StreamJobStatus.Running(Math.Min(100, percent)));
            }
            job.Set(new StreamJobStatus.Completed(Rows: 1_250));
        }
        catch (OperationCanceledException)
        {
            job.Set(new StreamJobStatus.Cancelled(percent));
        }
    }
}

public sealed record RenderMetricRow(string Scenario, string Mode, string Throughput, string Allocated, string Notes);

public sealed record FanOutMetricRow(string Architecture, string Streams, string Memory, string Cpu, string P95Latency);

public static class BenchmarkData
{
    public static IReadOnlyList<RenderMetricRow> RenderMetrics { get; } =
    [
        new("Todo page (10 items)", "Normal rendering", "11,000 req/s", "58 KB", "Builds and escapes full widget tree per request"),
        new("Todo page (10 items)", "Compiled templates", "37,500 to 41,200 req/s", "21 KB", "Static UTF-8 segments copied; 2.7x faster"),
        new("Static bytes baseline", "Unrendered HTTP response", "54,000 to 66,000 req/s", "Minimal", "Same byte payload without widget rendering"),
    ];

    public static IReadOnlyList<FanOutMetricRow> FanOutMetrics { get; } =
    [
        new("Stateless app-chosen patches", "900 HTTP/2 streams", "0.4 GB", "90% of 1 core", "< 230 ms"),
        new("Cached whole-page HTML diffing", "900 HTTP/2 streams", "1.1 GB", "Higher GC", "~1,800 ms"),
    ];
}
