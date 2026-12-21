using System.Diagnostics;

namespace Hyper.Tests;

/// <summary>
/// Runs tests/browser/viewer-identity.mjs against a Site that this fixture starts. The script is plain
/// <c>node:test</c>, so it also runs alone with <c>node --test</c>. A case that the script marks as a todo for
/// a named issue does not fail the run.
/// </summary>
public sealed class RailMapViewerTests(SiteProcess site) : IClassFixture<SiteProcess>
{
    [Fact]
    public async Task ViewerKeepsItsCameraIdentityAndCleanupAcrossServerPatches()
    {
        var folder = Path.Combine(SiteProcess.Root, "tests", "browser");
        Assert.True(Directory.Exists(Path.Combine(folder, "node_modules", "playwright-core")),
            "Run `npm ci` in tests/browser first.");
        var start = new ProcessStartInfo("node", ["--test", "--test-reporter=spec", "viewer-identity.mjs"])
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["BASE_URL"] = site.BaseAddress.ToString().TrimEnd('/');
        using var node = Process.Start(start)!;
        var cancel = TestContext.Current.CancellationToken;
        var stderr = node.StandardError.ReadToEndAsync(cancel);
        var stdout = node.StandardOutput.ReadToEndAsync(cancel);
        await node.WaitForExitAsync(cancel);

        // Node exits with 0 when only todo cases fail, so its exit code is the verdict. Its JUnit reporter lists a
        // failed todo as a failure, which would make the known cases look like regressions.
        Assert.True(node.ExitCode == 0, $"Browser checks failed (exit {node.ExitCode}):\n{await stdout}\n{await stderr}");
    }
}
