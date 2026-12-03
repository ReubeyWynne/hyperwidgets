using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Hyper.Tests;

/// <summary>The services of a test host. Each host keeps its own Hyper settings, so tests can run in parallel.</summary>
internal static class Hosts
{
    public static IServiceProvider Services(Action<HyperOptions>? configure = null) =>
        new ServiceCollection().AddHyper(configure).BuildServiceProvider();

    public static readonly IServiceProvider Templates = Services();
    public static readonly IServiceProvider NoTemplates = Services(o => o.CompiledTemplates = false);

    public static IServiceProvider For(bool templates) => templates ? Templates : NoTemplates;

    /// <summary>A request to a host with these services.</summary>
    public static DefaultHttpContext Context(IServiceProvider services) => new() { RequestServices = services };

    public static HyperOptions Options(this IServiceProvider services) => services.GetRequiredService<HyperOptions>();
}
