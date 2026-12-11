using System.Text.Json;
using Skirmish.Game;
using Skirmish.Ui;

namespace Skirmish;

// Every route of the game is a record with a static Handle method. The UI builds its requests from the records,
// so no URL is written twice. Every route below /play belongs to one player, by the token in the URL.
// A real game would use a sign-in instead.

/// <summary>The front page, where a player names a town and picks an alliance.</summary>
[Route("GET /")]
public sealed partial record Home
{
    public static JoinPage Handle(Home _) => new();
}

/// <summary>Adds a player's town to the kingdom and sends the browser to the game.</summary>
[Route("POST /join")]
public sealed partial record JoinGame
{
    public static Patch Handle(JoinGame _, Signals signals, World w)
    {
        var name = signals.Get(JoinPage.TownName)?.Trim();
        if (string.IsNullOrEmpty(name)) name = "Nameless";
        if (name.Length > 24) name = name[..24];
        var alliance = World.Alliances.FirstOrDefault(a => a.Tag == signals.Get(JoinPage.AllianceTag)) ?? World.Alliances[0];
        var player = w.Join(name, alliance);
        // The URL is built by the server from a generated token, and JsonEncodedText escapes it for a string literal.
#pragma warning disable HW0004
        return Patch.Script($"location.href = \"{JsonEncodedText.Encode(new PlayPage(player.Token).Url)}\"");
#pragma warning restore HW0004
    }
}

/// <summary>One player's view of the kingdom. An unknown token goes back to the front page.</summary>
[Route("GET /play/{Token}")]
public sealed partial record PlayPage(string Token)
{
    public static IResult Handle(PlayPage r, World w, Forecasts f) =>
        w.Find(r.Token) is { } player ? new GamePage(w.Snapshot, player, f) : Results.Redirect(new Home().Url);
}

/// <summary>
/// One stream per tab. It starts from the revision that the page showed, or from the last one that the browser received
/// before it reconnected, and turns each change of the world into this player's patches. It keeps no copy of the page.
/// </summary>
[Route("GET /play/{Token}/live")]
public sealed partial record Live(string Token, long? Since = null)
{
    public static IResult Handle(Live r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        return Patch.Stream(request => Changes(request, w, player, f, r.Since));
    }

    private static async IAsyncEnumerable<Patch> Changes(StreamRequest request, World w, Player player, Forecasts f, long? since)
    {
        using var online = w.Connect(player);
        var from = long.TryParse(request.LastEventId, out var last) ? last : since ?? 0;
        await foreach (var change in w.Watch(from, TimeSpan.FromMilliseconds(100), request.Aborted))
        {
            var id = change.After.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture);
            yield return (GameView.For(change, player, f) ?? Patch.PageElements(new GamePage(change.After, player, f), "app")).WithId(id);
            // The pump has written the patch by the time that the sequence resumes, so the stats include it.
            yield return Patch.Signals(Meter.Of(request.Stats));
        }
    }
}

/// <summary>Selects a town and answers with the player's side panel.</summary>
[Route("POST /play/{Token}/select/{Id}")]
public sealed partial record SelectTown(string Token, int Id)
{
    public static IResult Handle(SelectTown r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        player.Selection = w.Snapshot.Town(r.Id) is not null ? new Selection.Town(r.Id) : new Selection.None();
        return GameView.Selection(w.Snapshot, player, f);
    }
}

/// <summary>Clears the selection and answers with the player's side panel.</summary>
[Route("POST /play/{Token}/select/none")]
public sealed partial record ClearSelection(string Token)
{
    public static IResult Handle(ClearSelection r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        player.Selection = new Selection.None();
        return GameView.Selection(w.Snapshot, player, f);
    }
}

/// <summary>Opens a battle report in the player's side panel.</summary>
[Route("POST /play/{Token}/report/{Id}")]
public sealed partial record OpenReport(string Token, int Id)
{
    public static IResult Handle(OpenReport r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        player.Selection = new Selection.Report(r.Id);
        return GameView.Selection(w.Snapshot, player, f);
    }
}

/// <summary>Sends a share of the player's troops against another town.</summary>
[Route("POST /play/{Token}/attack/{Target}/{Percent}")]
public sealed partial record Attack(string Token, int Target, int Percent)
{
    public static IResult Handle(Attack r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        w.Send(player, r.Target, r.Percent);
        // The live stream shows the march. This response shows the panel with the new number of free slots at once.
        return Patch.Widgets(GamePage.SidePanelBox(w.Snapshot, player, f));
    }
}

// War plans. Each handler checks the rule again, whatever the page showed, and answers with the player's own panel.
// The live stream sends what the plan changed for everyone, this player included.

/// <summary>Opens a plan in the player's side panel.</summary>
[Route("POST /play/{Token}/plan/{Id}")]
public sealed partial record OpenPlan(string Token, int Id)
{
    public static IResult Handle(OpenPlan r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        player.Selection = new Selection.Plan(r.Id);
        return GameView.Selection(w.Snapshot, player, f);
    }
}

/// <summary>Proposes a joint attack on a town and opens the new plan.</summary>
[Route("POST /play/{Token}/plans/propose/{Target}")]
public sealed partial record ProposePlan(string Token, int Target)
{
    public static IResult Handle(ProposePlan r, World w, Forecasts f)
    {
        if (w.Find(r.Token) is not { } player) return Results.NoContent();
        if (w.Propose(player, r.Target, out var id) == World.PlanResult.Done) player.Selection = new Selection.Plan(id);
        return GameView.Selection(w.Snapshot, player, f);
    }
}

/// <summary>Pledges a share of the player's army to a plan.</summary>
[Route("POST /play/{Token}/plans/{Id}/pledge/{Percent}")]
public sealed partial record PledgePlan(string Token, int Id, int Percent)
{
    public static IResult Handle(PledgePlan r, World w, Forecasts f) => PlanActions.Act(r.Token, w, f, (p, world) => world.Pledge(p, r.Id, r.Percent));
}

/// <summary>Takes the player's pledge back from a plan.</summary>
[Route("POST /play/{Token}/plans/{Id}/withdraw")]
public sealed partial record WithdrawPlan(string Token, int Id)
{
    public static IResult Handle(WithdrawPlan r, World w, Forecasts f) => PlanActions.Act(r.Token, w, f, (p, world) => world.Withdraw(p, r.Id));
}

/// <summary>Sets a plan to launch after a number of seconds.</summary>
[Route("POST /play/{Token}/plans/{Id}/schedule/{Seconds}")]
public sealed partial record SchedulePlan(string Token, int Id, int Seconds)
{
    public static IResult Handle(SchedulePlan r, World w, Forecasts f) => PlanActions.Act(r.Token, w, f, (p, world) => world.Schedule(p, r.Id, r.Seconds));
}

/// <summary>Launches a plan now.</summary>
[Route("POST /play/{Token}/plans/{Id}/launch")]
public sealed partial record LaunchPlan(string Token, int Id)
{
    public static IResult Handle(LaunchPlan r, World w, Forecasts f) => PlanActions.Act(r.Token, w, f, (p, world) => world.LaunchPlan(p, r.Id));
}

/// <summary>Cancels a plan.</summary>
[Route("POST /play/{Token}/plans/{Id}/cancel")]
public sealed partial record CancelPlan(string Token, int Id)
{
    public static IResult Handle(CancelPlan r, World w, Forecasts f) => PlanActions.Act(r.Token, w, f, (p, world) => world.Cancel(p, r.Id));
}

internal static class PlanActions
{
    /// <summary>
    /// Runs a plan action for the player. A refused action still answers with the current panels,
    /// so the page shows why the control is disabled now.
    /// </summary>
    public static IResult Act(string token, World w, Forecasts f, Func<Player, World, World.PlanResult> action)
    {
        if (w.Find(token) is not { } player) return Results.NoContent();
        action(player, w);
        return GameView.Selection(w.Snapshot, player, f);
    }
}
