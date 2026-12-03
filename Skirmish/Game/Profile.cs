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
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Write(TownView town, int kingdom, DateTimeOffset now)
    {
        var source = new { family = "skirmish", line = (long?)null, offset = (long?)null, receiptAtUtc = now, observedAtUtc = now, origin = "skirmish:world" };
        object Complete() => new { status = "complete", reason = (string?)null, note = (string?)null, sources = new[] { source } };
        object Absent(string note) => new { status = "absent", reason = "notOffered", note, sources = Array.Empty<object>() };
        object Block(Stats s) => new { attack = s.Attack, defense = s.Defense, lethality = s.Lethality, health = s.Health };
        var b = town.Bonuses;

        var profile = new
        {
            version = 1,
            kingdom,
            asOf = new { line = 0, offset = 0, heartbeatUtc = now },
            player = new
            {
                identity = new
                {
                    uid = town.Id, name = town.Name, kingdom, allianceId = town.Alliance.Id, allianceTag = town.Alliance.Tag,
                    allianceName = town.Alliance.Name, power = town.Power, source,
                },
                heroes = town.Heroes.Select(h => new
                {
                    heroId = h.HeroId, level = h.Level, trainingLevel = (int?)null, stars = h.Stars, widgetLevel = (int?)null,
                    skills = Array.Empty<object>(), gear = Array.Empty<object>(), source,
                }),
                arrangements = Array.Empty<object>(),
                wallDefenceHeroes = town.Heroes.Select(h => h.HeroId),
                gear = new { governor = Array.Empty<object>(), hero = Array.Empty<object>(), spare = Array.Empty<object>() },
                troops = town.Troops.Select(r => Stack(r, "home", source))
                    .Concat(town.Marching.Select(r => Stack(r, "marching", source))),
                truegold = Array.Empty<object>(),
                capacity = new
                {
                    marchTroopLimit = (object?)null, rallyTroopCap = (long?)null, rallyJoinSlots = (int?)null,
                    marchSlots = World.MarchSlots, observedPeakOwnMarches = (int?)null, peakSource = (object?)null,
                },
                queues = Array.Empty<object>(),
                bonuses = new
                {
                    basis = "reportBuffMap", rawMap = Array.Empty<object>(),
                    infantry = Block(b.Infantry), cavalry = Block(b.Cavalry), archer = Block(b.Archer), allSoldier = Block(b.AllSoldier),
                    effectiveInfantry = Block(b.Effective(TroopType.Infantry)),
                    effectiveCavalry = Block(b.Effective(TroopType.Cavalry)),
                    effectiveArcher = Block(b.Effective(TroopType.Archer)),
                    townCentre = Block(b.TownCentre), timed = Array.Empty<object>(), source,
                },
                widgets = Array.Empty<object>(),
                evidence = new
                {
                    identity = Complete(), heroes = Complete(), gear = Absent("The demo has no gear."),
                    governorGear = Absent("The demo has no governor gear."), troops = Complete(),
                    truegold = Absent("Truegold levels are on the troop rows."), capacity = Complete(),
                    queues = Absent("The demo has no queues."), bonuses = Complete(), widgets = Absent("The demo has no widgets."),
                    marchSpeed = Absent("Every march moves at the same speed."),
                },
            },
            holders = Array.Empty<object>(),
            alliances = World.Alliances.Select(a => new { allianceId = a.Id, tag = a.Tag }),
        };
        return JsonSerializer.Serialize(profile, Options);
    }

    private static object Stack(TroopRow r, string scope, object source) => new
    {
        type = r.Type.ToString().ToLowerInvariant(), tier = r.Tier, truegold = r.Truegold, count = r.Count, scope, source,
    };
}
