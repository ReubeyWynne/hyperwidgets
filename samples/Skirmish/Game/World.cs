using System.Collections.Immutable;
using Hyper;

namespace Skirmish.Game;

public sealed record Alliance(long Id, string Tag, string Name, string Colour);

public enum MarchPhase { Outbound, Returning }

/// <summary>A town as pages see it. Every view is immutable, so a page renders one consistent moment.</summary>
public sealed record TownView(
    int Id, string Name, int X, int Y, Alliance Alliance, bool IsBot,
    Army Troops, Army Marching, int Walls, Drill Drill,
    long Kills, long Lost, int Wins, int Losses, bool Online)
{
    public long Home => Troops.Total;
    public long MarchingTroops => Marching.Total;

    /// <summary>A rough measure of strength: troops weighted by type and drill, plus the walls' worth at home.</summary>
    public long Power
    {
        get
        {
            var all = Troops + Marching;
            return (long)(all.Infantry * (1 + 0.08 * Drill.Infantry) * 1.0 + all.Cavalry * (1 + 0.08 * Drill.Cavalry) * 1.3
                + all.Archer * (1 + 0.08 * Drill.Archer) * 1.1 + Troops.Total * 0.06 * Walls);
        }
    }

    /// <summary>The key of the town's element on the map. The live stream sends a town again when its view changes.</summary>
    public string Key => $"town-{Id}";

    /// <summary>Whether the two views hold the same data. Every field is a value, so record equality is enough.</summary>
    public bool SameAs(TownView other) => this == other;
}

public sealed record MarchView(int Id, int OwnerId, int FromId, int ToId, Alliance Alliance, MarchPhase Phase,
    long DepartMs, long ArriveMs, long Troops);

public sealed record ReportView(int Id, long AtMs, int AttackerId, string AttackerName, Alliance AttackerAlliance,
    int DefenderId, string DefenderName, Alliance DefenderAlliance, bool AttackerWon, int Rounds,
    Army AttackerStart, Army AttackerLeft, Army DefenderStart, Army DefenderLeft, long[] AttackerCurve, long[] DefenderCurve);

public sealed record Snapshot(long Revision, long NowMs, ImmutableArray<TownView> Towns, ImmutableArray<MarchView> Marches,
    ImmutableArray<ReportView> Reports, ImmutableArray<PlanView> Plans)
{
    private readonly Dictionary<int, TownView> townById = IndexTowns(Towns);
    private readonly Dictionary<int, PlanView> planById = IndexPlans(Plans);

    private static Dictionary<int, TownView> IndexTowns(ImmutableArray<TownView> towns)
    {
        var map = new Dictionary<int, TownView>(towns.Length);
        foreach (var t in towns) map.TryAdd(t.Id, t);
        return map;
    }

    private static Dictionary<int, PlanView> IndexPlans(ImmutableArray<PlanView> plans)
    {
        var map = new Dictionary<int, PlanView>(plans.Length);
        foreach (var p in plans) map.TryAdd(p.Id, p);
        return map;
    }

    public TownView? Town(int id) => townById.GetValueOrDefault(id);

    public PlanView? Plan(int id) => planById.GetValueOrDefault(id);

    public bool Equals(Snapshot? other) =>
        other is not null
        && Revision == other.Revision
        && NowMs == other.NowMs
        && Towns == other.Towns
        && Marches == other.Marches
        && Reports == other.Reports
        && Plans == other.Plans;

    public override int GetHashCode() => HashCode.Combine(Revision, NowMs, Towns, Marches, Reports, Plans);
}

/// <summary>What one browser tab has selected. It is the player's own view state, so it lives with the player.</summary>
public abstract record Selection
{
    public sealed record None : Selection;
    public sealed record Town(int Id) : Selection;
    public sealed record Report(int Id) : Selection;
    public sealed record Plan(int Id) : Selection;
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
public sealed partial class World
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

    private sealed class Town
    {
        public required int Id;
        public required string Name;
        public required int X, Y;
        public required Alliance Alliance;
        public required bool IsBot;
        public required Army Troops;
        public required Army Garrison; // what training restores
        public required int Walls;
        public required Drill Drill;
        public long Kills, Lost;
        public int Wins, Losses;
    }

    private sealed class March
    {
        public required int Id;
        public required Town Owner;
        public required Town Target;
        public required Army Troops;
        public required MarchPhase Phase;
        public required long DepartMs, ArriveMs;
        public Plan? Plan;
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
    public Snapshot Snapshot => Volatile.Read(ref snapshot);

    public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public World()
    {
        foreach (var name in BotNames(34))
            AddTown(name, Alliances[random.Next(Alliances.Length)], isBot: true);
        snapshot = Build();
        history[snapshot.Revision % History] = new Step(snapshot, []);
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

    private SendResult Launch(Town owner, int targetId, int percent, Plan? plan = null)
    {
        if (towns.FirstOrDefault(t => t.Id == targetId) is not { } target) return SendResult.Unknown;
        if (target == owner) return SendResult.OwnTown;
        if (marches.Count(m => m.Owner == owner) >= MarchSlots) return SendResult.NoSlots;
        var sent = owner.Troops.Times(Math.Clamp(percent, 1, 100) / 100.0);
        if (sent.Total == 0) return SendResult.NoTroops;
        owner.Troops -= sent;
        var now = NowMs;
        marches.Add(new March
        {
            Id = nextId++, Owner = owner, Target = target, Troops = sent, Phase = MarchPhase.Outbound,
            DepartMs = now, ArriveMs = now + TravelMs(owner, target), Plan = plan,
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
                    march.Owner.Troops += march.Troops;
                }
            }
            changed |= TickPlans(now);
            if (bots) changed |= MoveBots() | MovePlanBots();
            if (training) changed |= Train();
            if (changed) Commit();
        }
    }

    private void Arrive(March march, long now)
    {
        var attacker = new Side(march.Troops, march.Owner.Drill);
        var defender = new Side(march.Target.Troops, march.Target.Drill, march.Target.Walls);
        var result = Engine.Battle(attacker, defender, new Rng((uint)march.Id * 2654435761u), curve: true);

        var attackerLost = attacker.Troops.Total - result.AttackerLeft.Total;
        var defenderLost = defender.Troops.Total - result.DefenderLeft.Total;
        march.Owner.Kills += defenderLost;
        march.Owner.Lost += attackerLost;
        march.Target.Kills += attackerLost;
        march.Target.Lost += defenderLost;
        if (result.AttackerWon) { march.Owner.Wins++; march.Target.Losses++; }
        else { march.Owner.Losses++; march.Target.Wins++; }
        march.Target.Troops = result.DefenderLeft;
        if (march.Plan is { } plan) Record(plan, result.AttackerWon, defenderLost, attackerLost);

        reports.Insert(0, new ReportView(nextId++, now, march.Owner.Id, march.Owner.Name, march.Owner.Alliance,
            march.Target.Id, march.Target.Name, march.Target.Alliance, result.AttackerWon, result.Rounds,
            attacker.Troops, result.AttackerLeft, defender.Troops, result.DefenderLeft, result.AttackerCurve, result.DefenderCurve));
        if (reports.Count > 60) reports.RemoveAt(reports.Count - 1);

        if (result.AttackerLeft.Total == 0) marches.Remove(march);
        else
        {
            march.Troops = result.AttackerLeft;
            march.Phase = MarchPhase.Returning;
            march.DepartMs = now;
            march.ArriveMs = now + TravelMs(march.Owner, march.Target);
        }
    }

    private static readonly TroopType[] AllTroopTypes = [TroopType.Infantry, TroopType.Cavalry, TroopType.Archer];

    private Dictionary<Town, Army>? AwayByTown()
    {
        if (marches.Count == 0) return null;
        var map = new Dictionary<Town, Army>(Math.Min(marches.Count, towns.Count));
        foreach (var m in marches)
            map[m.Owner] = map.GetValueOrDefault(m.Owner) + m.Troops;
        return map;
    }

    /// <summary>Restores each type by 3% of the garrison's size, so a beaten town recovers in about half a minute.</summary>
    private bool Train()
    {
        var awayByTown = AwayByTown();
        var changed = false;
        foreach (var town in towns)
        {
            var away = awayByTown is not null ? awayByTown.GetValueOrDefault(town) : Army.None;
            foreach (var type in AllTroopTypes)
            {
                var missing = town.Garrison[type] - town.Troops[type] - away[type];
                if (missing <= 0) continue;
                town.Troops = town.Troops.With(type, town.Troops[type] + Math.Min(missing, Math.Max(1, town.Garrison[type] * 3 / 100)));
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Each second, about one bot sends half its army at a nearby town of another alliance.</summary>
    private bool MoveBots()
    {
        var ready = towns.Where(t => t.IsBot && !marches.Any(m => m.Owner == t)
            && t.Troops.Total > t.Garrison.Total * 0.7).ToList();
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
        var size = isBot ? 30_000 + random.Next(40_000) : 60_000;
        var infantry = 0.3 + random.NextDouble() * 0.2;
        var cavalry = 0.2 + random.NextDouble() * 0.2;
        var army = new Army((long)(size * infantry), (long)(size * cavalry), (long)(size * (1 - infantry - cavalry)));
        var town = new Town
        {
            Id = nextId++, Name = name, X = x, Y = y, Alliance = alliance, IsBot = isBot,
            Troops = army, Garrison = army,
            Walls = isBot ? random.Next(4) : 2,
            Drill = isBot ? new Drill(random.Next(4), random.Next(4), random.Next(4)) : new Drill(1, 1, 1),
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

    /// <summary>Publishes a new snapshot, with the events that tell pages what changed.</summary>
    private void Commit() => Publish(snapshot, Build());

    private Snapshot Build()
    {
        var online = players.Values.Where(p => p.Streams > 0).Select(p => p.TownId).ToHashSet();
        var awayByTown = AwayByTown();
        var views = ImmutableArray.CreateBuilder<TownView>(towns.Count);
        foreach (var t in towns)
        {
            var away = awayByTown is not null ? awayByTown.GetValueOrDefault(t) : Army.None;
            views.Add(new TownView(t.Id, t.Name, t.X, t.Y, t.Alliance, t.IsBot,
                t.Troops, away, t.Walls, t.Drill, t.Kills, t.Lost, t.Wins, t.Losses, online.Contains(t.Id)));
        }
        var marchViews = ImmutableArray.CreateBuilder<MarchView>(marches.Count);
        foreach (var m in marches)
        {
            marchViews.Add(new MarchView(m.Id, m.Owner.Id,
                m.Phase == MarchPhase.Outbound ? m.Owner.Id : m.Target.Id,
                m.Phase == MarchPhase.Outbound ? m.Target.Id : m.Owner.Id,
                m.Owner.Alliance, m.Phase, m.DepartMs, m.ArriveMs, m.Troops.Total));
        }
        return new Snapshot((snapshot?.Revision ?? 0) + 1, NowMs, views.MoveToImmutable(), marchViews.MoveToImmutable(), [.. reports], PlanViews());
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
