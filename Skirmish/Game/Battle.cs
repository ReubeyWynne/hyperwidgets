namespace Skirmish.Game;

public enum TroopType { Infantry = 0, Cavalry = 1, Archer = 2 }

/// <summary>Troops of one type and tier, as the Observatory records a troop stack.</summary>
public sealed record TroopRow(TroopType Type, int Tier, int Truegold, long Count);

/// <summary>Bonus totals in percent for each troop type, in the order infantry, cavalry, archer.</summary>
public sealed record EngineBonuses(double[] Atk, double[] Let, double[] Def, double[] Hea)
{
    public static EngineBonuses None { get; } = new([0, 0, 0], [0, 0, 0], [0, 0, 0], [0, 0, 0]);
}

/// <summary>
/// Base stats per troop type and tier. The real values live in Kingslop's <c>_data/combat.json</c>, which this demo
/// can't read, so these are placeholders with the same shape: defence and health favour infantry, attack and lethality
/// favour archers, and each tier is a fixed step stronger than the one below.
/// </summary>
public static class TroopTable
{
    private static readonly (double Atk, double Let, double Def, double Hea)[] Types =
    [
        (1.00, 1.00, 1.30, 1.30), // infantry
        (1.15, 1.10, 1.10, 1.00), // cavalry
        (1.30, 1.25, 0.85, 0.90), // archer
    ];

    /// <summary>The tier from which a type has its second troop skill (ambush, bands or volley). An assumption of the demo.</summary>
    public const int SecondSkillTier = 7;

    public static (double Atk, double Let, double Def, double Hea) Stats(TroopType type, int tier)
    {
        var step = 1 + 0.18 * (Math.Clamp(tier, 1, 11) - 1);
        var t = Types[(int)type];
        return (t.Atk * step, t.Let * step, t.Def * step, t.Hea * step);
    }
}

/// <summary>One army, ready to fight: troop counts per type and blended attack and defence per type.</summary>
public sealed record Side(long[] N, double[] A, double[] D, bool[] SecondSkill)
{
    public long Total => N[0] + N[1] + N[2];

    public Side WithCounts(long[] n) => this with { N = n };

    /// <summary>
    /// Blends the tiers inside each type by their share of the troops, as the engine's prepare does.
    /// Attack is attack times lethality and defence is defence times health, each with its bonus.
    /// </summary>
    public static Side Prepare(IEnumerable<TroopRow> rows, EngineBonuses bonuses)
    {
        var n = new long[3];
        var a = new double[3];
        var d = new double[3];
        var s2 = new bool[3];
        foreach (var group in rows.Where(r => r.Count > 0).GroupBy(r => r.Type))
        {
            var t = (int)group.Key;
            var total = group.Sum(r => r.Count);
            double atk = 0, def = 0;
            foreach (var row in group)
            {
                var s = TroopTable.Stats(row.Type, row.Tier);
                var share = (double)row.Count / total;
                atk += share * s.Atk * s.Let;
                def += share * s.Def * s.Hea;
                if (row.Tier >= TroopTable.SecondSkillTier) s2[t] = true;
            }
            n[t] = total;
            a[t] = atk * (1 + bonuses.Atk[t] / 100) * (1 + bonuses.Let[t] / 100);
            d[t] = def * (1 + bonuses.Def[t] / 100) * (1 + bonuses.Hea[t] / 100);
        }
        return new Side(n, a, d, s2);
    }
}

/// <summary>The outcome of one battle. Totals are sampled per round for the report's chart.</summary>
public sealed record BattleResult(bool AttackerWon, int Rounds, long[] AttackerLeft, long[] DefenderLeft, long[] AttackerCurve, long[] DefenderCurve);

/// <summary>
/// The rally-fight loop that the Observatory's planner runs on Kingslop's battle engine (the Frakinator model), without
/// hero skills or Truegold rolls. Both armies strike every round. Every type that still has troops attacks the front-most
/// enemy type that still stands (infantry, then cavalry, then archers). Losses apply before the next round, and the fight
/// ends when one side has no troops. Damage per attack is ceil(sqrt(N_type × N0) × A / D / 100 × mod × (1 − 0.0001 × round)),
/// with N0 the smaller army at the start.
/// </summary>
public static class Engine
{
    private const double Counter = 1.1, Bands = 1.1, Ambush = 0.2, Volley = 0.1, Fatigue = 0.0001;
    private const int MaxRounds = 3000;

    /// <summary>Infantry beats cavalry, cavalry beats archers, archers beat infantry.</summary>
    private static readonly int[] Beats = [1, 2, 0];

    public static BattleResult Battle(Side a, Side b, Rng rand, bool curve = false)
    {
        var na = (long[])a.N.Clone();
        var nb = (long[])b.N.Clone();
        long totA = a.Total, totB = b.Total;
        var armyMin = Math.Min(totA, totB);
        var round = 0;
        var curveA = curve ? new List<long> { totA } : null;
        var curveB = curve ? new List<long> { totB } : null;
        if (totA > 0 && totB > 0)
        {
            var ka = new long[3];
            var kb = new long[3];
            while (round < MaxRounds)
            {
                round++;
                Array.Clear(ka);
                Array.Clear(kb);
                Strike(a, b, na, nb, armyMin, round, rand, kb);
                Strike(b, a, nb, na, armyMin, round, rand, ka);
                totA = totB = 0;
                for (var t = 0; t < 3; t++)
                {
                    na[t] = Math.Max(0, na[t] - ka[t]);
                    nb[t] = Math.Max(0, nb[t] - kb[t]);
                    totA += na[t];
                    totB += nb[t];
                }
                curveA?.Add(totA);
                curveB?.Add(totB);
                if (totA == 0 || totB == 0) break;
            }
        }
        return new BattleResult(totB == 0 && totA > 0, round, na, nb, curveA?.ToArray() ?? [], curveB?.ToArray() ?? []);
    }

    private static void Strike(Side att, Side def, long[] nAtt, long[] nDef, long armyMin, int round, Rng rand, long[] kills)
    {
        for (var t = 0; t < 3; t++)
        {
            var n = nAtt[t];
            if (n <= 0) continue;
            var target = nDef[0] > 0 ? 0 : nDef[1] > 0 ? 1 : nDef[2] > 0 ? 2 : -1;
            if (target < 0) return;
            if (t == 1 && att.SecondSkill[1] && target == 0 && nDef[2] > 0 && rand.Next() < Ambush) target = 2;
            var a = att.A[t] * (Beats[t] == target ? Counter : 1);
            var d = def.D[target] * (t == 1 && target == 0 && def.SecondSkill[0] ? Bands : 1);
            if (d <= 0) continue;
            var lost = Dead(n, armyMin, a, d, 1, round);
            if (t == 2 && att.SecondSkill[2] && rand.Next() < Volley) lost *= 2;
            kills[target] += lost;
        }
    }

    /// <summary>The kill law. Doubling both armies doubles every death, so a fight depends on the size ratio and not the scale.</summary>
    public static long Dead(long n, long armyMin, double a, double d, double mod, int round) =>
        (long)Math.Ceiling(Math.Sqrt((double)n * armyMin) * a / d / 100 * mod * (1 - Fatigue * round));

    /// <summary>Many seeded battles. Draw i always uses the same seed, so two army sizes face the same dice.</summary>
    public static Forecast Fight(Side attacker, Side defender, int draws = 200, uint seed = 1)
    {
        var wins = 0;
        var left = new List<long>(draws);
        var foeLeft = new List<long>(draws);
        var rounds = new List<long>(draws);
        for (var i = 0; i < draws; i++)
        {
            var r = Battle(attacker, defender, new Rng(seed + (uint)(i + 1) * 7919));
            if (r.AttackerWon) wins++;
            left.Add(r.AttackerLeft.Sum());
            foeLeft.Add(r.DefenderLeft.Sum());
            rounds.Add(r.Rounds);
        }
        var (low, high) = Wilson(wins, draws);
        return new Forecast(attacker.Total, (double)wins / draws, low, high, Band.Of(left), Band.Of(foeLeft), Band.Of(rounds));
    }

    /// <summary>
    /// The smallest army in the attacker's mix whose win chance reaches <paramref name="target"/>, to within 3%.
    /// Returns null when even twelve times the defender's army falls short.
    /// </summary>
    public static long? SmallestClearing(Func<long, Side> build, Side defender, double target = 0.9, int draws = 48)
    {
        var foe = Math.Max(1, defender.Total);
        var top = Math.Max(1000, foe * 12);
        var seen = new Dictionary<long, bool>();
        bool Clears(long troops)
        {
            if (!seen.TryGetValue(troops, out var ok))
                seen[troops] = ok = Fight(build(troops), defender, draws).Win >= target - 1e-9;
            return ok;
        }

        long low = Math.Max(1, foe / 50), high = foe;
        if (Clears(high))
        {
            while (high > low && Clears(Math.Max(low, high * 2 / 3))) high = Math.Max(low, high * 2 / 3);
            low = Math.Max(1, high * 2 / 3);
        }
        else
        {
            while (!Clears(high))
            {
                if (high >= top) return null;
                low = high;
                high = Math.Min(top, high * 3 / 2);
            }
        }
        while ((double)(high - low) / high > 0.03)
        {
            var mid = (low + high) / 2;
            if (mid == low || mid == high) break;
            if (Clears(mid)) high = mid; else low = mid;
        }
        return high;
    }

    /// <summary>95% Wilson score interval for k wins in n draws.</summary>
    public static (double Low, double High) Wilson(int k, int n)
    {
        if (n == 0) return (0, 1);
        const double z = 1.959964;
        double p = (double)k / n, d = 1 + z * z / n;
        var centre = (p + z * z / (2 * n)) / d;
        var half = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / d;
        return (Math.Max(0, centre - half), Math.Min(1, centre + half));
    }

    /// <summary>Counts for a total in the given type shares, with the remainder on the largest share.</summary>
    public static long[] Split(long total, double[] ratio)
    {
        var counts = ratio.Select(r => (long)Math.Floor(total * r)).ToArray();
        var left = total - counts.Sum();
        var largest = Array.IndexOf(ratio, ratio.Max());
        counts[largest] += left;
        return counts;
    }
}

public sealed record Band(long P10, long P50, long P90)
{
    public static Band Of(List<long> values)
    {
        values.Sort();
        long At(double q) => values.Count == 0 ? 0 : values[(int)Math.Round((values.Count - 1) * q)];
        return new Band(At(0.1), At(0.5), At(0.9));
    }
}

public sealed record Forecast(long Troops, double Win, double WinLow, double WinHigh, Band AttackerLeft, Band DefenderLeft, Band Rounds);

/// <summary>Mulberry32, the same small seeded generator that the engine uses, so a seed always gives the same battle.</summary>
public sealed class Rng(uint seed)
{
    private uint state = seed;

    public double Next()
    {
        unchecked
        {
            state += 0x6D2B79F5;
            var t = state;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + (t ^ (t >> 7)) * (t | 61);
            return ((t ^ (t >> 14)) >> 0) / 4294967296.0;
        }
    }
}
