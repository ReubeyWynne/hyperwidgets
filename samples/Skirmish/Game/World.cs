using System.Collections.Immutable;
using Hyper;

namespace Skirmish.Game;

public sealed record Alliance(long Id, string Tag, string Name, string Colour);

public enum MarchPhase { Outbound, Returning }

/// <summary>A town as pages see it. Every view is immutable, so a page renders one consistent moment.</summary>
public sealed record TownView(
    int Id, string Name, int X, int Y, Alliance Alliance, bool IsBot,
    ImmutableArray<TroopRow> Troops, ImmutableArray<TroopRow> Marching, Bonuses Bonuses, ImmutableArray<Hero> Heroes,
    long Kills, long Lost, int Wins, int Losses, bool Online)
{
    public long Home => Troops.Sum(r => r.Count);
    public long Power => Troops.Concat(Marching).Sum(r => (long)(r.Count * Math.Pow(r.Tier, 1.5) * 0.4));
    public long MarchingTroops => Marching.Sum(r => r.Count);
    public long HomeOf(TroopType type) => Troops.Where(r => r.Type == type).Sum(r => r.Count);

    /// <summary>The key of the town's element on the map. The live stream sends a town again when its view changes.</summary>
    public string Key => $"town-{Id}";

    /// <summary>Whether the two views hold the same data. Record equality compares the arrays by reference only.</summary>
    public bool SameAs(TownView other) =>
        this with { Troops = other.Troops, Marching = other.Marching, Heroes = other.Heroes } == other
        && Troops.SequenceEqual(other.Troops) && Marching.SequenceEqual(other.Marching) && Heroes.SequenceEqual(other.Heroes);
}

public sealed record MarchView(int Id, int OwnerId, int FromId, int ToId, Alliance Alliance, MarchPhase Phase,
    long DepartMs, long ArriveMs, long Troops);

public sealed record ReportView(int Id, long AtMs, int AttackerId, string AttackerName, Alliance AttackerAlliance,
    int DefenderId, string DefenderName, Alliance DefenderAlliance, bool AttackerWon, int Rounds,
    long[] AttackerStart, long[] AttackerLeft, long[] DefenderStart, long[] DefenderLeft, long[] AttackerCurve, long[] DefenderCurve);

public sealed record Snapshot(long Revision, long NowMs, ImmutableArray<TownView> Towns, ImmutableArray<MarchView> Marches,
    ImmutableArray<ReportView> Reports)
{
    public TownView? Town(int id) => Towns.FirstOrDefault(t => t.Id == id);
}

/// <summary>What one browser tab has selected. It is the player's own view state, so it lives with the player.</summary>
public abstract record Selection
{
    public sealed record None : Selection;
    public sealed record Town(int Id) : Selection;
    public sealed record Report(int Id) : Selection;
}

public sealed class Player(string token, int townId)
{
    public string Token { get; } = token;
    public int TownId { get; } = townId;
    public Selection Selection { get; set; } = new Selection.None();
    public int Streams;
}

/// <summary>
/// The whole game, server-side. Commands change the state under one lock and then publish a new snapshot and a change,
/// and every open page renders again from the snapshot. Bots, marches and training run on a timer in <see cref="Ticker"/>.
/// </summary>
public sealed class World
{
    public const int Size = 48;
    public const int Kingdom = 2129;
    public const int MarchSlots = 3;
    public const double TilesPerSecond = 1.6;

    public static readonly ImmutableArray<Alliance> Alliances =
    [
        new(101, "ASH", "Ashen Vow", "#e07a52"),
        new(102, "TID", "Tidewardens", "#5fa8d3"),
        new(103, "OAK", "Oakheart", "#9cc46a"),
        new(104, "SUN", "Sunforged", "#e8c55a"),
    ];

    private static readonly (int Id, string Name)[] HeroPool =
    [
        (50004, "Howard"), (50005, "Gordon"), (50006, "Quinn"), (50007, "Chenko"), (50009, "Helga"), (50010, "Eric"),
        (50011, "Amadeus"), (50012, "Jabel"), (50013, "Hilde"), (50014, "Margot"), (50015, "Ava"), (50016, "Petra"),
    ];

    private sealed class Town
    {
        public required int Id;
        public required string Name;
        public required int X, Y;
        public required Alliance Alliance;
        public required bool IsBot;
        public required List<TroopRow> Troops;
        public required ImmutableArray<TroopRow> Garrison; // what training restores
        public required Bonuses Bonuses;
        public required ImmutableArray<Hero> Heroes;
        public long Kills, Lost;
        public int Wins, Losses;
    }

    private sealed class March
    {
        public required int Id;
        public required Town Owner;
        public required Town Target;
        public required List<TroopRow> Troops;
        public required MarchPhase Phase;
        public required long DepartMs, ArriveMs;
    }

    private readonly Lock gate = new();
    private readonly List<Town> towns = [];
    private readonly List<March> marches = [];
    private readonly List<ReportView> reports = [];
    private readonly Dictionary<string, Player> players = [];
    private readonly Random random = new(2129);
    private readonly bool[,] occupied = new bool[Size, Size];
    private int nextId = 1;
    private Snapshot snapshot;

    public Terrain Terrain { get; } = Terrain.Generate(Size, 2129);
    public ChangeFeed Changes { get; } = new();
    public Snapshot Snapshot => Volatile.Read(ref snapshot);

    public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public World()
    {
        foreach (var name in BotNames(34))
            AddTown(name, Alliances[random.Next(Alliances.Length)], isBot: true);
        snapshot = Build();
    }

    // Players

    public Player Join(string name, Alliance alliance)
    {
        lock (gate)
        {
            var town = AddTown(name, alliance, isBot: false);
            var player = new Player(Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)), town.Id);
            players[player.Token] = player;
            Commit();
            return player;
        }
    }

    public Player? Find(string token)
    {
        lock (gate) return players.GetValueOrDefault(token);
    }

    /// <summary>Counts an open live stream for the player until the result is disposed, so the map shows who is online.</summary>
    public IDisposable Connect(Player player)
    {
        Connected(player, +1);
        return new Connection(this, player);
    }

    private sealed class Connection(World world, Player player) : IDisposable
    {
        private int disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0) world.Connected(player, -1);
        }
    }

    private void Connected(Player player, int delta)
    {
        lock (gate)
        {
            player.Streams += delta;
            Commit();
        }
    }

    public IEnumerable<Player> Players
    {
        get { lock (gate) return [.. players.Values]; }
    }

    // Commands. Each one checks that it is allowed now, whatever the page showed.

    public enum SendResult { Sent, NoTroops, NoSlots, OwnTown, Unknown }

    public SendResult Send(Player player, int targetId, int percent)
    {
        lock (gate)
        {
            var owner = towns.First(t => t.Id == player.TownId);
            var result = Launch(owner, targetId, percent);
            if (result == SendResult.Sent) Commit();
            return result;
        }
    }

    /// <summary>How long a march from one town to another takes, in seconds.</summary>
    public static double MarchSeconds(TownView from, TownView to) =>
        Math.Max(3, Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2)) / TilesPerSecond);

    public static bool CanAttack(TownView own, TownView target, Snapshot s) =>
        own.Id != target.Id && own.Home > 0 && s.Marches.Count(m => m.OwnerId == own.Id) < MarchSlots;

    private SendResult Launch(Town owner, int targetId, int percent)
    {
        if (towns.FirstOrDefault(t => t.Id == targetId) is not { } target) return SendResult.Unknown;
        if (target == owner) return SendResult.OwnTown;
        if (marches.Count(m => m.Owner == owner) >= MarchSlots) return SendResult.NoSlots;
        var share = Math.Clamp(percent, 1, 100) / 100.0;
        var sent = new List<TroopRow>();
        for (var i = 0; i < owner.Troops.Count; i++)
        {
            var row = owner.Troops[i];
            var count = (long)Math.Floor(row.Count * share);
            if (count <= 0) continue;
            sent.Add(row with { Count = count });
            owner.Troops[i] = row with { Count = row.Count - count };
        }
        if (sent.Count == 0) return SendResult.NoTroops;
        var now = NowMs;
        marches.Add(new March
        {
            Id = nextId++, Owner = owner, Target = target, Troops = sent, Phase = MarchPhase.Outbound,
            DepartMs = now, ArriveMs = now + TravelMs(owner, target),
        });
        return SendResult.Sent;
    }

    private static long TravelMs(Town a, Town b) =>
        (long)(Math.Max(3, Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) / TilesPerSecond) * 1000);

    // The clock

    /// <summary>Resolves arrivals and returns, and runs the bots and training when asked. Publishes once if anything changed.</summary>
    public void Tick(bool bots, bool training)
    {
        lock (gate)
        {
            var now = NowMs;
            var changed = false;
            foreach (var march in marches.Where(m => m.ArriveMs <= now).ToList())
            {
                changed = true;
                if (march.Phase == MarchPhase.Outbound) Arrive(march, now);
                else
                {
                    marches.Remove(march);
                    foreach (var row in march.Troops) AddTroops(march.Owner, row);
                }
            }
            if (bots) changed |= MoveBots();
            if (training) changed |= Train();
            if (changed) Commit();
        }
    }

    private void Arrive(March march, long now)
    {
        var attacker = Side.Prepare(march.Troops, march.Owner.Bonuses.ForEngine());
        var defender = Side.Prepare(march.Target.Troops, march.Target.Bonuses.ForEngine());
        var result = Engine.Battle(attacker, defender, new Rng((uint)march.Id * 2654435761u), curve: true);

        var attackerLost = attacker.Total - result.AttackerLeft.Sum();
        var defenderLost = defender.Total - result.DefenderLeft.Sum();
        march.Owner.Kills += defenderLost;
        march.Owner.Lost += attackerLost;
        march.Target.Kills += attackerLost;
        march.Target.Lost += defenderLost;
        if (result.AttackerWon) { march.Owner.Wins++; march.Target.Losses++; }
        else { march.Owner.Losses++; march.Target.Wins++; }

        var standing = Survivors(defender.N, result.DefenderLeft, march.Target.Troops);
        march.Target.Troops.Clear();
        march.Target.Troops.AddRange(standing);
        var survivors = Survivors(attacker.N, result.AttackerLeft, march.Troops);

        reports.Insert(0, new ReportView(nextId++, now, march.Owner.Id, march.Owner.Name, march.Owner.Alliance,
            march.Target.Id, march.Target.Name, march.Target.Alliance, result.AttackerWon, result.Rounds,
            attacker.N, result.AttackerLeft, defender.N, result.DefenderLeft, Sample(result.AttackerCurve), Sample(result.DefenderCurve)));
        if (reports.Count > 60) reports.RemoveAt(reports.Count - 1);

        if (survivors.Count == 0) marches.Remove(march);
        else
        {
            march.Troops = survivors;
            march.Phase = MarchPhase.Returning;
            march.DepartMs = now;
            march.ArriveMs = now + TravelMs(march.Owner, march.Target);
        }
    }

    /// <summary>Takes each type's losses from its tiers in proportion to their counts.</summary>
    private static List<TroopRow> Survivors(long[] start, long[] left, List<TroopRow> rows)
    {
        var output = new List<TroopRow>();
        foreach (var group in rows.GroupBy(r => r.Type))
        {
            var t = (int)group.Key;
            if (start[t] == 0) continue;
            var keep = (double)left[t] / start[t];
            var remaining = left[t];
            var list = group.ToList();
            for (var i = 0; i < list.Count; i++)
            {
                var count = i == list.Count - 1 ? remaining : Math.Min(remaining, (long)Math.Round(list[i].Count * keep));
                remaining -= count;
                if (count > 0) output.Add(list[i] with { Count = count });
            }
        }
        return output;
    }

    private static long[] Sample(long[] curve)
    {
        if (curve.Length <= 120) return curve;
        return [.. Enumerable.Range(0, 120).Select(i => curve[(int)Math.Round(i * (curve.Length - 1) / 119.0)])];
    }

    private static void AddTroops(Town town, TroopRow row)
    {
        var i = town.Troops.FindIndex(r => r.Type == row.Type && r.Tier == row.Tier && r.Truegold == row.Truegold);
        if (i < 0) town.Troops.Add(row);
        else town.Troops[i] = town.Troops[i] with { Count = town.Troops[i].Count + row.Count };
    }

    /// <summary>Restores each garrison row by 3% of its full size, so a beaten town recovers in about half a minute.</summary>
    private bool Train()
    {
        var changed = false;
        foreach (var town in towns)
        {
            foreach (var full in town.Garrison)
            {
                var i = town.Troops.FindIndex(r => r.Type == full.Type && r.Tier == full.Tier && r.Truegold == full.Truegold);
                var have = i < 0 ? 0 : town.Troops[i].Count;
                var marching = marches.Where(m => m.Owner == town).SelectMany(m => m.Troops)
                    .Where(r => r.Type == full.Type && r.Tier == full.Tier).Sum(r => r.Count);
                if (have + marching >= full.Count) continue;
                var add = Math.Min(full.Count - have - marching, Math.Max(1, full.Count * 3 / 100));
                AddTroops(town, full with { Count = add });
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Each second, about one bot sends half its army at a nearby town of another alliance.</summary>
    private bool MoveBots()
    {
        var ready = towns.Where(t => t.IsBot && !marches.Any(m => m.Owner == t)
            && t.Troops.Sum(r => r.Count) > t.Garrison.Sum(r => r.Count) * 0.7).ToList();
        if (ready.Count == 0 || random.NextDouble() > 0.8) return false;
        var bot = ready[random.Next(ready.Count)];
        var targets = towns.Where(t => t.Alliance != bot.Alliance && Math.Abs(t.X - bot.X) + Math.Abs(t.Y - bot.Y) <= 20).ToList();
        if (targets.Count == 0) return false;
        var target = targets[random.Next(targets.Count)];
        return Launch(bot, target.Id, 35 + random.Next(30)) == SendResult.Sent;
    }

    // Setup

    private Town AddTown(string name, Alliance alliance, bool isBot)
    {
        var (x, y) = FreeSpot();
        var rows = new List<TroopRow>();
        var size = isBot ? 30_000 + random.Next(40_000) : 60_000;
        var top = isBot ? 6 + random.Next(4) : 9;
        var mix = new[] { 0.4 + random.NextDouble() * 0.2, 0.2 + random.NextDouble() * 0.15, 0.0 };
        mix[2] = 1 - mix[0] - mix[1];
        foreach (var type in Enum.GetValues<TroopType>())
        {
            var count = (long)(size * mix[(int)type]);
            rows.Add(new TroopRow(type, top, top >= 9 ? random.Next(4) : 0, count * 7 / 10));
            rows.Add(new TroopRow(type, top - 2, 0, count * 3 / 10));
        }
        double Pct(int low, int high) => Math.Round(low + random.NextDouble() * (high - low), 1);
        Stats Block(int low, int high) => new(Pct(low, high), Pct(low, high), Pct(low, high), Pct(low, high));
        var bonuses = new Bonuses(Block(60, 180), Block(60, 180), Block(60, 180), Block(15, 45), Block(0, 15));
        var heroes = HeroPool.OrderBy(_ => random.Next()).Take(3)
            .Select(h => new Hero(h.Id, h.Name, 40 + random.Next(40), 1 + random.Next(5))).ToImmutableArray();

        var town = new Town
        {
            Id = nextId++, Name = name, X = x, Y = y, Alliance = alliance, IsBot = isBot,
            Troops = rows, Garrison = [.. rows], Bonuses = bonuses, Heroes = heroes,
        };
        towns.Add(town);
        return town;
    }

    /// <summary>A 2 × 2 footprint on land, with a tile of space around it, away from the kingdom's edge.</summary>
    private (int X, int Y) FreeSpot()
    {
        for (var attempt = 0; attempt < 5000; attempt++)
        {
            int x = 3 + random.Next(Size - 7), y = 3 + random.Next(Size - 7);
            var free = true;
            for (var dx = -1; dx <= 2 && free; dx++)
                for (var dy = -1; dy <= 2 && free; dy++)
                    free = !occupied[x + dx, y + dy] && Terrain.IsLand(x + dx, y + dy);
            if (!free) continue;
            for (var dx = -1; dx <= 2; dx++)
                for (var dy = -1; dy <= 2; dy++)
                    occupied[x + dx, y + dy] = true;
            return (x, y);
        }
        throw new InvalidOperationException("The kingdom is full.");
    }

    private IEnumerable<string> BotNames(int count)
    {
        string[] first = ["Bram", "Cor", "Eld", "Fen", "Gar", "Hal", "Isen", "Jor", "Kel", "Lun", "Mor", "Nor", "Os", "Pel", "Quil", "Rav", "Sel", "Thal", "Ul", "Vey", "Wyn", "Yar"];
        string[] second = ["hold", "watch", "mere", "gate", "ford", "crag", "fell", "moor", "reach", "spire", "vale", "wick"];
        var used = new HashSet<string>();
        while (used.Count < count) used.Add(first[random.Next(first.Length)] + second[random.Next(second.Length)]);
        return used;
    }

    // Snapshots

    /// <summary>Publishes the new snapshot with the keys of the towns whose views changed, so live pages render only those towns.</summary>
    private void Commit()
    {
        var before = snapshot.Towns.ToDictionary(t => t.Id);
        var next = Build();
        Volatile.Write(ref snapshot, next);
        Changes.Publish(next.Towns.Where(t => !before.TryGetValue(t.Id, out var old) || !old.SameAs(t)).Select(t => t.Key));
    }

    private Snapshot Build()
    {
        var online = players.Values.Where(p => p.Streams > 0).Select(p => p.TownId).ToHashSet();
        var views = towns.Select(t => new TownView(t.Id, t.Name, t.X, t.Y, t.Alliance, t.IsBot,
            [.. t.Troops.Where(r => r.Count > 0).OrderBy(r => r.Type).ThenByDescending(r => r.Tier)],
            [.. marches.Where(m => m.Owner == t).SelectMany(m => m.Troops)],
            t.Bonuses, t.Heroes, t.Kills, t.Lost, t.Wins, t.Losses, online.Contains(t.Id))).ToImmutableArray();
        var marchViews = marches.Select(m => new MarchView(m.Id, m.Owner.Id,
            m.Phase == MarchPhase.Outbound ? m.Owner.Id : m.Target.Id,
            m.Phase == MarchPhase.Outbound ? m.Target.Id : m.Owner.Id,
            m.Owner.Alliance, m.Phase, m.DepartMs, m.ArriveMs, m.Troops.Sum(r => r.Count))).ToImmutableArray();
        return new Snapshot((snapshot?.Revision ?? 0) + 1, NowMs, views, marchViews, [.. reports]);
    }
}

/// <summary>Runs the clock: arrivals four times a second, bots every second and training every three seconds.</summary>
public sealed class Ticker(World world) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        var tick = 0;
        while (await timer.WaitForNextTickAsync(ct))
        {
            tick++;
            world.Tick(bots: tick % 4 == 0, training: tick % 12 == 0);
        }
    }
}
