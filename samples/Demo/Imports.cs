using System.Runtime.CompilerServices;

namespace Demo;

/// <summary>The states of an import. The UI renders one representation for each of them.</summary>
public abstract record ImportStatus
{
    public sealed record Running(int Percent) : ImportStatus;
    public sealed record Completed(int Rows) : ImportStatus;
    public sealed record Cancelled(int Percent) : ImportStatus;
}

/// <summary>One running or finished import. Only <see cref="ImportJobs"/> changes it.</summary>
public sealed class ImportJob(int id)
{
    private readonly Lock gate = new();
    private TaskCompletionSource changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int Id { get; } = id;
    public ImportStatus Status { get; private set; } = new ImportStatus.Running(0);
    public bool IsRunning => Status is ImportStatus.Running;

    internal CancellationTokenSource Cancellation { get; } = new();
    internal Task Work { get; set; } = Task.CompletedTask;

    internal void Set(ImportStatus status)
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

    /// <summary>
    /// Yields the current status, then the latest status after each change, until the job stops running.
    /// A slow watcher skips intermediate values instead of falling behind.
    /// </summary>
    public async IAsyncEnumerable<ImportStatus> Watch([EnumeratorCancellation] CancellationToken ct)
    {
        while (true)
        {
            ImportStatus current;
            Task next;
            lock (gate)
            {
                current = Status;
                next = changed.Task;
            }

            yield return current;
            if (current is not ImportStatus.Running) yield break;
            await next.WaitAsync(ct);
        }
    }
}

/// <summary>
/// A singleton that owns every import. Requests come and go; the jobs and their cancellation sources
/// live here, so any request can find a job by its ID.
/// </summary>
public sealed class ImportJobs
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, ImportJob> jobs = [];
    private int nextId = 1;

    /// <summary>The most recent job. A real app would keep one per user.</summary>
    public ImportJob? Latest { get; private set; }

    public ImportJob? Find(int id)
    {
        lock (gate) return jobs.GetValueOrDefault(id);
    }

    /// <summary>Starts an import, or returns the one that is already running.</summary>
    public ImportJob Start()
    {
        lock (gate)
        {
            if (Latest is { IsRunning: true } running) return running;

            var job = new ImportJob(nextId++);
            jobs[job.Id] = job;
            Latest = job;
            job.Work = Task.Run(() => RunAsync(job));
            return job;
        }
    }

    /// <summary>Requests cancellation and waits until the job has recorded its final status.</summary>
    public async Task CancelAsync(int id)
    {
        if (Find(id) is not { } job) return;
        await job.Cancellation.CancelAsync();
        await job.Work;
    }

    private static async Task RunAsync(ImportJob job)
    {
        // Stands in for real work. A real importer would be a service with its own constructor dependencies,
        // for example an IDbContextFactory for database access outside a request.
        var percent = 0;
        try
        {
            while (percent < 100)
            {
                await Task.Delay(40, job.Cancellation.Token);
                percent++;
                job.Set(new ImportStatus.Running(percent));
            }
            job.Set(new ImportStatus.Completed(Rows: 1_250));
        }
        catch (OperationCanceledException)
        {
            job.Set(new ImportStatus.Cancelled(percent));
        }
    }
}
