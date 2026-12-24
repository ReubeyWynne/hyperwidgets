using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// One player's page as patches. Given what changed in the world, it returns the patches that bring that player's page
/// up to date, and nothing else renders. Each event names the parts that it can touch, and each part compares only its
/// own rows before and after, so a commit costs the rows that it changed.
/// </summary>
public static class GameView
{
    /// <summary>
    /// The patches for one change, or null when the change doesn't say what happened, for example after the page fell
    /// too far behind. The page must then render in full.
    /// </summary>
    public static Patch? For(WorldChange change, Player player, Forecasts forecasts)
    {
        if (change is not { Before: { } b, Events: { } events }) return null;
        var a = change.After;
        var token = player.Token;
        var own = a.Town(player.TownId)!;
        var ownBefore = b.Town(player.TownId) ?? own;
        var patches = new List<Patch>();

        List<GameEvent.TownChanged>? towns = null;
        List<GameEvent>? marches = null;
        List<GameEvent.PlanChanged>? plans = null;
        var hasReports = false;
        for (var i = 0; i < events.Count; i++)
        {
            switch (events[i])
            {
                case GameEvent.TownChanged t: (towns ??= []).Add(t); break;
                case GameEvent.MarchStarted or GameEvent.MarchTurned or GameEvent.MarchEnded: (marches ??= []).Add(events[i]); break;
                case GameEvent.PlanChanged p: (plans ??= []).Add(p); break;
                case GameEvent.ReportFiled: hasReports = true; break;
            }
        }

        // Towns: the marker of each town that changed, and the troop counts as signals.
        if (towns is not null)
        {
            var joined = towns.Any(t => t.Before is null);
            if (joined)
            {
                Keyed(patches, "map-towns", MapView.Markers(b, ownBefore, token), MapView.Markers(a, own, token), MapView.Towns);
                Keyed(patches, "find-town-list", FindTownList.RowsFor(b, token), FindTownList.RowsFor(a, token), rows => new FindTownList(rows));
            }
            Dictionary<string, string?>? troops = null;
            foreach (var t in towns)
            {
                if (t.Before is null)
                {
                    (troops ??= [])[Troops.Entry(t.After.Id)] = Troops.Value(t.After);
                    continue;
                }
                var marker = TownMarker.From(t.After, t.After.Id == own.Id, token);
                if (marker != TownMarker.From(t.Before, t.Before.Id == own.Id, token)) patches.Add(Patch.Widgets(marker));
                var row = FindTownRow.From(t.After, token);
                if (row != FindTownRow.From(t.Before, token)) patches.Add(Patch.Widgets(row));
                var afterTroops = Troops.Value(t.After);
                if (Troops.Value(t.Before) != afterTroops) (troops ??= [])[Troops.Entry(t.After.Id)] = afterTroops;
            }
            if (troops is not null) patches.Add(Patch.Signals(Troops.Group, troops));
        }

        // The player's own numbers in the top bar.
        if (ownBefore != own)
        {
            var was = OwnStats.For(ownBefore);
            var stats = OwnStats.For(own).Where(kv => was[kv.Key] != kv.Value).ToDictionary();
            if (stats.Count > 0) patches.Add(Patch.Signals(OwnStats.Group, stats));
        }

        // The leaderboard changes only when kills, names or who is online change.
        if (towns is not null && towns.Any(t => t.Before is null || t.Before.Kills != t.After.Kills || t.Before.Online != t.After.Online))
            Keyed(patches, "leader-rows", Leaderboard.RowsFor(b, ownBefore, token), Leaderboard.RowsFor(a, own, token), Leaderboard.List);

        if (marches is not null)
        {
            Keyed(patches, "map-marches", MapView.MarchItems(b, ownBefore), MapView.MarchItems(a, own), MapView.Marches);
            Keyed(patches, "march-rows", MarchesPanel.RowsFor(b, ownBefore), MarchesPanel.RowsFor(a, own), MarchesPanel.List);
        }
        if (marches is not null || plans is not null)
            Keyed(patches, "map-marks", [.. MapView.MarkItems(b, ownBefore)], [.. MapView.MarkItems(a, own)], MapView.Marks);

        if (hasReports)
        {
            Keyed(patches, "reports-mine", ReportsPanel.MineFor(b, ownBefore, token), ReportsPanel.MineFor(a, own, token), ReportsPanel.MineList);
            Keyed(patches, "reports-feed", ReportsPanel.FeedFor(b, token), ReportsPanel.FeedFor(a, token), ReportsPanel.FeedList);
        }

        if (plans is not null && plans.Any(p => p.After.Alliance == own.Alliance))
        {
            Keyed(patches, "plan-rows", PlansPanel.RowsFor(b, ownBefore, token), PlansPanel.RowsFor(a, own, token), PlansPanel.List);
            Keyed(patches, "plan-board-rows", PlanBoardList.RowsFor(b, ownBefore, token), PlanBoardList.RowsFor(a, own, token), PlanBoardList.List);
        }

        // The side panel shows the selected thing next to the player's own town, so it changes with either of them.
        var selected = player.Selection;
        var panelChanged = ownBefore != own
            || (marches is not null && marches.Any(e => Touches(e, own.Id)))
            || selected switch
            {
                Selection.Town { Id: var id } => (towns is not null && towns.Any(t => t.After.Id == id)) || (plans is not null && plans.Any(p => p.After.TargetId == id)),
                Selection.Plan { Id: var id } => plans is not null && plans.Any(p => p.After.Id == id),
                _ => false,
            };
        // A panel that is a record with the same values, such as the welcome panel after an unrelated change, stays.
        if (panelChanged && !GamePage.SidePanel(b, player, forecasts).Equals(GamePage.SidePanel(a, player, forecasts)))
            patches.Add(Patch.Widgets(GamePage.SidePanelBox(a, player, forecasts)));
        if (selected is Selection.Plan { Id: var planId } && plans is not null && plans.Any(p => p.After.Id == planId))
            patches.Add(Patch.Widgets(MapView.SelectionLayer(a, own, player)));

        return Patch.Combine(patches);
    }

    /// <summary>The patches for the player's own selection, which only that player's actions change.</summary>
    public static Patch Selection(Snapshot s, Player player, Forecasts forecasts) =>
        Patch.Widgets(GamePage.SidePanelBox(s, player, forecasts), MapView.SelectionLayer(s, s.Town(player.TownId)!, player));

    private static bool Touches(GameEvent e, int townId) => e switch
    {
        GameEvent.MarchStarted m => m.March.OwnerId == townId || m.March.ToId == townId,
        GameEvent.MarchTurned m => m.After.OwnerId == townId,
        GameEvent.MarchEnded m => m.March.OwnerId == townId || m.March.ToId == townId,
        _ => false,
    };

    /// <summary>
    /// Brings one keyed list from its rows before to its rows after: removes the rows that left, adds each new row after
    /// the row before it, and replaces each row that changed. A row that changed places is removed and added again at
    /// its new place.
    /// </summary>
    /// <remarks>
    /// A list that becomes empty, or stops being empty, goes whole. Its own element can change then, because a layout
    /// widget fills its parent when one of its children expands, and an empty list has no child that expands.
    /// </remarks>
    private static void Keyed<T>(List<Patch> patches, string listKey, IReadOnlyList<T> before, IReadOnlyList<T> after,
        Func<IReadOnlyList<T>, Widget> whole) where T : Component
    {
        if ((before.Count == 0) != (after.Count == 0))
        {
            patches.Add(Patch.Widgets(whole(after)));
            return;
        }
        var old = before.ToDictionary(r => r.Key!);
        var now = after.Select(r => r.Key!).ToHashSet();
        var moved = Moved(before.Where(r => now.Contains(r.Key!)).Select(r => r.Key!).ToList(),
            after.Where(r => old.ContainsKey(r.Key!)).Select(r => r.Key!).ToList());
        foreach (var row in before)
            if (!now.Contains(row.Key!) || moved.Contains(row.Key!)) patches.Add(Patch.Remove(row.Key!));
        for (var i = 0; i < after.Count; i++)
        {
            var row = after[i];
            if (!old.TryGetValue(row.Key!, out var was) || moved.Contains(row.Key!))
                patches.Add(i == 0 ? Patch.Prepend(listKey, row) : Patch.After(after[i - 1].Key!, row));
            else if (!was.Equals(row))
                patches.Add(Patch.Widgets(row));
        }
    }

    /// <summary>
    /// The rows to move so that the rows that stayed end up in their new order: every row outside the longest run that
    /// is already in order. For the short lists of this page, a simple quadratic search is enough.
    /// </summary>
    private static HashSet<Key> Moved(List<Key> before, List<Key> after)
    {
        if (before.SequenceEqual(after)) return [];
        var position = before.Select((key, i) => (key, i)).ToDictionary(p => p.key, p => p.i);
        var at = after.Select(k => position[k]).ToArray();
        var length = new int[at.Length];
        var previous = new int[at.Length];
        var best = -1;
        for (var i = 0; i < at.Length; i++)
        {
            length[i] = 1;
            previous[i] = -1;
            for (var j = 0; j < i; j++)
                if (at[j] < at[i] && length[j] + 1 > length[i]) { length[i] = length[j] + 1; previous[i] = j; }
            if (best < 0 || length[i] > length[best]) best = i;
        }
        var keep = new HashSet<Key>();
        for (var i = best; i >= 0; i = previous[i]) keep.Add(after[i]);
        return [.. after.Where(k => !keep.Contains(k))];
    }
}
