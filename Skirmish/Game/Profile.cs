using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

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
/// <remarks>
/// The profile is built as a <see cref="JsonObject"/>, which needs no reflection or generated metadata, so it works
/// under Native AOT. A node can have only one parent, so each repeated section is a new node.
/// </remarks>
public static class ProfileJson
{
    public static string Write(TownView town, int kingdom, DateTimeOffset now)
    {
        JsonObject Source() => new()
        {
            ["family"] = "skirmish", ["line"] = null, ["offset"] = null,
            ["receiptAtUtc"] = now, ["observedAtUtc"] = now, ["origin"] = "skirmish:world",
        };
        JsonObject Complete() => new() { ["status"] = "complete", ["reason"] = null, ["note"] = null, ["sources"] = new JsonArray(Source()) };
        JsonObject Absent(string note) => new() { ["status"] = "absent", ["reason"] = "notOffered", ["note"] = note, ["sources"] = new JsonArray() };
        JsonObject Block(Stats s) => new() { ["attack"] = s.Attack, ["defense"] = s.Defense, ["lethality"] = s.Lethality, ["health"] = s.Health };
        JsonObject Stack(TroopRow r, string scope) => new()
        {
            ["type"] = r.Type.ToString().ToLowerInvariant(), ["tier"] = r.Tier, ["truegold"] = r.Truegold, ["count"] = r.Count,
            ["scope"] = scope, ["source"] = Source(),
        };
        static JsonArray Array(IEnumerable<JsonNode?> items) => new([.. items]);
        var b = town.Bonuses;

        var profile = new JsonObject
        {
            ["version"] = 1,
            ["kingdom"] = kingdom,
            ["asOf"] = new JsonObject { ["line"] = 0, ["offset"] = 0, ["heartbeatUtc"] = now },
            ["player"] = new JsonObject
            {
                ["identity"] = new JsonObject
                {
                    ["uid"] = town.Id, ["name"] = town.Name, ["kingdom"] = kingdom, ["allianceId"] = town.Alliance.Id,
                    ["allianceTag"] = town.Alliance.Tag, ["allianceName"] = town.Alliance.Name, ["power"] = town.Power,
                    ["source"] = Source(),
                },
                ["heroes"] = Array(town.Heroes.Select(h => new JsonObject
                {
                    ["heroId"] = h.HeroId, ["level"] = h.Level, ["trainingLevel"] = null, ["stars"] = h.Stars, ["widgetLevel"] = null,
                    ["skills"] = new JsonArray(), ["gear"] = new JsonArray(), ["source"] = Source(),
                })),
                ["arrangements"] = new JsonArray(),
                ["wallDefenceHeroes"] = Array(town.Heroes.Select(h => (JsonNode)h.HeroId)),
                ["gear"] = new JsonObject { ["governor"] = new JsonArray(), ["hero"] = new JsonArray(), ["spare"] = new JsonArray() },
                ["troops"] = Array(town.Troops.Select(r => Stack(r, "home")).Concat(town.Marching.Select(r => Stack(r, "marching")))),
                ["truegold"] = new JsonArray(),
                ["capacity"] = new JsonObject
                {
                    ["marchTroopLimit"] = null, ["rallyTroopCap"] = null, ["rallyJoinSlots"] = null,
                    ["marchSlots"] = World.MarchSlots, ["observedPeakOwnMarches"] = null, ["peakSource"] = null,
                },
                ["queues"] = new JsonArray(),
                ["bonuses"] = new JsonObject
                {
                    ["basis"] = "reportBuffMap", ["rawMap"] = new JsonArray(),
                    ["infantry"] = Block(b.Infantry), ["cavalry"] = Block(b.Cavalry), ["archer"] = Block(b.Archer), ["allSoldier"] = Block(b.AllSoldier),
                    ["effectiveInfantry"] = Block(b.Effective(TroopType.Infantry)),
                    ["effectiveCavalry"] = Block(b.Effective(TroopType.Cavalry)),
                    ["effectiveArcher"] = Block(b.Effective(TroopType.Archer)),
                    ["townCentre"] = Block(b.TownCentre), ["timed"] = new JsonArray(), ["source"] = Source(),
                },
                ["widgets"] = new JsonArray(),
                ["evidence"] = new JsonObject
                {
                    ["identity"] = Complete(), ["heroes"] = Complete(), ["gear"] = Absent("The demo has no gear."),
                    ["governorGear"] = Absent("The demo has no governor gear."), ["troops"] = Complete(),
                    ["truegold"] = Absent("Truegold levels are on the troop rows."), ["capacity"] = Complete(),
                    ["queues"] = Absent("The demo has no queues."), ["bonuses"] = Complete(), ["widgets"] = Absent("The demo has no widgets."),
                    ["marchSpeed"] = Absent("Every march moves at the same speed."),
                },
            },
            ["holders"] = new JsonArray(),
            ["alliances"] = Array(World.Alliances.Select(a => new JsonObject { ["allianceId"] = a.Id, ["tag"] = a.Tag })),
        };

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
            profile.WriteTo(writer);
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
