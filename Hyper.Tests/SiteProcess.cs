using System.Diagnostics;
using System.Net.Sockets;

namespace Hyper.Tests;

/// <summary>
/// The Site running as its own process on a free local port, for browser checks. Each fixture starts fresh state,
/// so a browser script never meets the counters or streams of an earlier run. It needs a built Site. It serves plain
/// HTTP, so no certificate is needed, and a browser then opens one HTTP/1.1 connection for each stream.
/// </summary>
public sealed class SiteProcess : IAsyncLifetime
{
    private Process? process;
    private readonly List<string> output = [];

    public Uri BaseAddress { get; private set; } = new("https://localhost");

    public static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "global.json"))) directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("global.json was not found above the test assembly.");
        }
    }

    public async ValueTask InitializeAsync()
    {
        int port;
        using (var probe = new TcpListener(System.Net.IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        }
        BaseAddress = new Uri($"http://127.0.0.1:{port}");
        var start = new ProcessStartInfo("dotnet", ["run", "--project", Path.Combine(Root, "samples", "Site"), "-c", "Release", "--no-build", "--no-launch-profile"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Root,
        };
        start.Environment["ASPNETCORE_URLS"] = BaseAddress.ToString();
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        process = Process.Start(start) ?? throw new InvalidOperationException("The Site did not start.");
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.Add(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.Add(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var client = new HttpClient();
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited) throw new InvalidOperationException("The Site exited early:\n" + Log());
            try
            {
                if ((await client.GetAsync(new Uri(BaseAddress, "/hyperrail"))).IsSuccessStatusCode) return;
            }
            catch (HttpRequestException) { }
            await Task.Delay(250);
        }
        throw new TimeoutException("The Site did not answer within 90 seconds:\n" + Log());
    }

    public string Log()
    {
        lock (output) return string.Join('\n', output.TakeLast(30));
    }

    public ValueTask DisposeAsync()
    {
        if (process is { HasExited: false }) process.Kill(entireProcessTree: true);
        process?.Dispose();
        return ValueTask.CompletedTask;
    }
}
