using Hyper.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class PatchMirrorTests
{
    private sealed record Lamp(bool On, int Pulls) : Hyper.Page
    {
        public override string Title => "Lamp";

        protected override Widget Scaffold() => Column(children: [State(On), Count(Pulls)]);

        public static Widget State(bool on) => Text(on ? "On" : "Off", key: "state");

        public static Widget Count(int pulls) => Text($"{pulls} pulls", key: "count");
    }

    private static readonly IServiceProvider Services = new ServiceCollection().AddHyper().BuildServiceProvider();

    [Fact]
    public async Task ACompletePatchMatchesAFreshRender()
    {
        var (on, pulls) = (false, 0);
        var mirror = await PatchMirror.Open(Services, () => new Lamp(on, pulls));
        (on, pulls) = (true, 1);

        var cost = await mirror.Apply(Patch.Widgets(Lamp.State(on), Lamp.Count(pulls)));

        Assert.Equal(2, cost.Events);
        await mirror.AssertMatchesFreshRender();
    }

    [Fact]
    public async Task AForgottenWidgetFails()
    {
        var (on, pulls) = (false, 0);
        var mirror = await PatchMirror.Open(Services, () => new Lamp(on, pulls));
        (on, pulls) = (true, 1);

        await mirror.Apply(Patch.Widgets(Lamp.State(on)));

        await Assert.ThrowsAsync<PatchMismatchException>(mirror.AssertMatchesFreshRender);
    }
}
