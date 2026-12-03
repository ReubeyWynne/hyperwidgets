using System.Text.Json;
using System.Text.Json.Serialization;

namespace Skirmish.Game;

/// <summary>One stat block in percent, as the Observatory's <c>CastleStats</c> records it.</summary>
public sealed record Stats(double Attack, double Defense, double Lethality, double Health);

/// <summary>
/// A town's bonuses in the shape of the Observatory's <c>CastleBonuses</c>. Each <c>Effective*</c> block is the additive sum
/// of the type's own block and <c>AllSoldier</c>. The engine then applies the town centre factor, as the planner's adapter does.
/// </summary>
public sealed record Bonuses(Stats Infantry, Stats Cavalry, Stats Archer, Stats AllSoldier, Stats TownCentre)
{
    public Stats Effective(TroopType type)
    {
        var own = type switch { TroopType.Infantry => Infantry, TroopType.Cavalry => Cavalry, _ => Archer };
        return new Stats(own.Attack + AllSoldier.Attack, own.Defense + AllSoldier.Defense,
            own.Lethality + AllSoldier.Lethality, own.Health + AllSoldier.Health);
    }

    /// <summary>The engine's bonus totals: ((1 + effective) × (1 + town centre) − 1), in percent per type.</summary>
    public EngineBonuses ForEngine()
    {
        double Combine(double effective, double centre) => ((1 + effective / 100) * (1 + centre / 100) - 1) * 100;
        double[] Per(Func<Stats, double> stat) =>
            [.. Enum.GetValues<TroopType>().Select(t => Combine(stat(Effective(t)), stat(TownCentre)))];
        return new EngineBonuses(Per(s => s.Attack), Per(s => s.Lethality), Per(s => s.Defense), Per(s => s.Health));
    }
}

/// <summary>A hero by its game hero ID. The demo's battles don't model hero skills, as the planner reports for an unmodelled kit.</summary>
public sealed record Hero(int HeroId, string Name, int Level, int Stars);

/// <summary>
/// Writes a town as the Observatory's Castle profile JSON (<c>GET /castle/profile</c>), so that the planner's adapter
/// can read it. Sections the demo doesn't have are marked absent with the reason <c>notOffered</c>.
/// </summary>
public static class ProfileJson
{
    public static string Write(TownView town, int kingdom, DateTimeOffset now)
    {
        var source = new Source("skirmish", null, null, now, now, "skirmish:world");
        var complete = new EvidenceEntry("complete", null, null, [source]);
        EvidenceEntry Absent(string note) => new("absent", "notOffered", note, []);
        TroopStack Stack(TroopRow r, string scope) =>
            new(r.Type.ToString().ToLowerInvariant(), r.Tier, r.Truegold, r.Count, scope, source);
        var b = town.Bonuses;

        var profile = new CastleProfile(
            Version: 1,
            Kingdom: kingdom,
            AsOf: new ProfileClock(0, 0, now),
            Player: new PlayerProfile(
                Identity: new Identity(town.Id, town.Name, kingdom, town.Alliance.Id, town.Alliance.Tag, town.Alliance.Name, town.Power, source),
                Heroes: [.. town.Heroes.Select(h => new HeroProfile(h.HeroId, h.Level, null, h.Stars, null, [], [], source))],
                Arrangements: [],
                WallDefenceHeroes: [.. town.Heroes.Select(h => h.HeroId)],
                Gear: new GearSlots([], [], []),
                Troops: [.. town.Troops.Select(r => Stack(r, "home")), .. town.Marching.Select(r => Stack(r, "marching"))],
                Truegold: [],
                Capacity: new Capacity(null, null, null, World.MarchSlots, null, null),
                Queues: [],
                Bonuses: new BonusProfile(
                    "reportBuffMap", [], b.Infantry, b.Cavalry, b.Archer, b.AllSoldier,
                    b.Effective(TroopType.Infantry), b.Effective(TroopType.Cavalry), b.Effective(TroopType.Archer),
                    b.TownCentre, [], source),
                Widgets: [],
                Evidence: new Evidence(
                    Identity: complete, Heroes: complete, Gear: Absent("The demo has no gear."),
                    GovernorGear: Absent("The demo has no governor gear."), Troops: complete,
                    Truegold: Absent("Truegold levels are on the troop rows."), Capacity: complete,
                    Queues: Absent("The demo has no queues."), Bonuses: complete, Widgets: Absent("The demo has no widgets."),
                    MarchSpeed: Absent("Every march moves at the same speed."))),
            Holders: [],
            Alliances: [.. World.Alliances.Select(a => new AllianceRef(a.Id, a.Tag))]);
        return JsonSerializer.Serialize(profile, ProfileJsonContext.Default.CastleProfile);
    }
}

// The profile's shape, in the order that the Observatory writes it. The demo never fills the sections typed as
// object[], such as skills and gear, so they are always empty arrays.

public sealed record CastleProfile(
    int Version, int Kingdom, ProfileClock AsOf, PlayerProfile Player, object[] Holders, IReadOnlyList<AllianceRef> Alliances);

public sealed record ProfileClock(long Line, long Offset, DateTimeOffset HeartbeatUtc);

/// <summary>Where a section's data came from. Every section of the demo's profile comes from the world itself.</summary>
public sealed record Source(string Family, long? Line, long? Offset, DateTimeOffset ReceiptAtUtc, DateTimeOffset ObservedAtUtc, string Origin);

public sealed record PlayerProfile(
    Identity Identity, IReadOnlyList<HeroProfile> Heroes, object[] Arrangements, IReadOnlyList<int> WallDefenceHeroes,
    GearSlots Gear, IReadOnlyList<TroopStack> Troops, object[] Truegold, Capacity Capacity, object[] Queues,
    BonusProfile Bonuses, object[] Widgets, Evidence Evidence);

public sealed record Identity(
    int Uid, string Name, int Kingdom, long AllianceId, string AllianceTag, string AllianceName, long Power, Source Source);

public sealed record HeroProfile(
    int HeroId, int Level, int? TrainingLevel, int Stars, int? WidgetLevel, object[] Skills, object[] Gear, Source Source);

public sealed record GearSlots(object[] Governor, object[] Hero, object[] Spare);

public sealed record TroopStack(string Type, int Tier, int Truegold, long Count, string Scope, Source Source);

public sealed record Capacity(
    long? MarchTroopLimit, long? RallyTroopCap, int? RallyJoinSlots, int MarchSlots, int? ObservedPeakOwnMarches, Source? PeakSource);

public sealed record BonusProfile(
    string Basis, object[] RawMap, Stats Infantry, Stats Cavalry, Stats Archer, Stats AllSoldier,
    Stats EffectiveInfantry, Stats EffectiveCavalry, Stats EffectiveArcher, Stats TownCentre, object[] Timed, Source Source);

/// <summary>Whether a section is complete, or absent and why.</summary>
public sealed record EvidenceEntry(string Status, string? Reason, string? Note, IReadOnlyList<Source> Sources);

public sealed record Evidence(
    EvidenceEntry Identity, EvidenceEntry Heroes, EvidenceEntry Gear, EvidenceEntry GovernorGear, EvidenceEntry Troops,
    EvidenceEntry Truegold, EvidenceEntry Capacity, EvidenceEntry Queues, EvidenceEntry Bonuses, EvidenceEntry Widgets,
    EvidenceEntry MarchSpeed);

public sealed record AllianceRef(long AllianceId, string Tag);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(CastleProfile))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext;
