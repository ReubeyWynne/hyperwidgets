using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Demo.Pages;

// Development-only fixture for replacing an ancestor of a writing region and reopening its feed.
[Route("GET /write-race", Group = "write-race")]
public sealed partial record WriteRacePage : Page
{
    public override string Title => "Write race";

    protected override Widget Scaffold() =>
        Column(children: [
            Button("Replace parent", onPressed: Call(new ReplaceParent())),
            Slot(0),
        ]);

    public static WriteRacePage Handle(WriteRacePage route) => route;

    private static Widget Slot(int generation) =>
        Column(key: "write-race-slot", children: [
            Column(key: $"write-race-parent-{generation}", children: [
                new WriteRaceChild(generation) { LoadMode = RegionLoad.Lazy },
            ]),
        ]);

    [Route("GET /write-race/replace", Group = "write-race")]
    public sealed partial record ReplaceParent
    {
        public static Patch Handle(ReplaceParent route) => Patch.Widgets(Slot(1));
    }

    [Route("POST /write-race/sign-in", Group = "write-race-sign-in")]
    public sealed partial record SignIn
    {
        public static IResult Handle(SignIn route) => Results.SignIn(
            new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "Write race viewer")], CookieAuthenticationDefaults.AuthenticationScheme)),
            authenticationScheme: CookieAuthenticationDefaults.AuthenticationScheme);
    }

    [Route("GET /write-race/{Generation}/live", Group = "write-race")]
    public sealed partial record Live(int Generation)
    {
        public static async IAsyncEnumerable<Patch> Handle(Live route, WriteRaceStore store,
            [EnumeratorCancellation] CancellationToken ct)
        {
            yield return Patch.Widgets(Column(key: $"write-race-feed-{route.Generation}", children: [
                Text("Feed connected"),
                .. store.Titles.Select(title => Text(title)),
            ]));
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
    }
}

[Region("/write-race/{Generation}", Group = "write-race")]
public sealed partial record WriteRaceChild(int Generation) : Region
{
    private static readonly Signal<string> Draft = new("writeRaceDraft");

    protected override Widget Placeholder() => Text("Loading editor");

    [Load]
    public Widget Load() =>
        Column(children: [
            TextField(Draft, key: "write-race-draft", placeholder: "Draft"),
            Button("Save draft", onPressed: Actions.Save()),
            Column(children: [Column(key: $"write-race-feed-{Generation}", children: [])])
                .Init(Listen(new WriteRacePage.Live(Generation), SignalFilter.None)),
        ]);

    [Command("POST /save")]
    public Patch Save(Signals signals, WriteRaceStore store)
    {
        store.Titles.Enqueue(signals.Get(Draft) ?? "");
        return Patch.Signals(Draft, "");
    }
}

public sealed class WriteRaceStore
{
    public ConcurrentQueue<string> Titles { get; } = new();
}
