using Hyper;
using static Hyper.Widgets;

public sealed record TerminalPage : Page
{
    public override string Title => "Terminal stream";

    protected override Widget Scaffold() => Column(children: [
        Text("Ready", key: "stream-status"),
        RawButton(Text("Open stream"), Listen(new TerminalStream(), reopen: true)),
    ]);
}

[Route("GET /terminal/feed")]
public sealed partial record TerminalStream
{
    public static IResult Handle(TerminalStream route) => Patch.Stream(Follow);

    private static async IAsyncEnumerable<Patch> Follow(StreamRequest request)
    {
        await Task.CompletedTask;
        if (request.LastEventId is null)
        {
            yield return Patch.Widgets(Text("Checkpoint", key: "stream-status")).WithId("checkpoint");
            yield break;
        }

        yield return Patch.End(Patch.Widgets(Text("Complete", key: "stream-status")));
    }
}
