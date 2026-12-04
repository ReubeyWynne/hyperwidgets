namespace Skirmish.Game;

public enum TroopType { Infantry = 0, Cavalry = 1, Archer = 2 }

/// <summary>Troop counts by type. Every army in the game, at home, on the march or in a report, is one of these.</summary>
public readonly record struct Army(long Infantry, long Cavalry, long Archer)
{
    public static Army None => default;

    public long Total => Infantry + Cavalry + Archer;

    public long this[TroopType type] => type switch
    {
        TroopType.Infantry => Infantry,
        TroopType.Cavalry => Cavalry,
        _ => Archer,
    };

    public Army With(TroopType type, long count) => type switch
    {
        TroopType.Infantry => this with { Infantry = count },
        TroopType.Cavalry => this with { Cavalry = count },
        _ => this with { Archer = count },
    };

    /// <summary>Each type scaled by <paramref name="share"/> and rounded down.</summary>
    public Army Times(double share) =>
        new((long)Math.Floor(Infantry * share), (long)Math.Floor(Cavalry * share), (long)Math.Floor(Archer * share));

    public static Army operator +(Army a, Army b) => new(a.Infantry + b.Infantry, a.Cavalry + b.Cavalry, a.Archer + b.Archer);

    public static Army operator -(Army a, Army b) => new(a.Infantry - b.Infantry, a.Cavalry - b.Cavalry, a.Archer - b.Archer);
}

/// <summary>A town's training: each level of drill adds to one type's attack.</summary>
public readonly record struct Drill(int Infantry, int Cavalry, int Archer)
{
    public int this[TroopType type] => type switch
    {
        TroopType.Infantry => Infantry,
        TroopType.Cavalry => Cavalry,
        _ => Archer,
    };
}

/// <summary>One army ready to fight, with the town's drill and, for a defender, its walls.</summary>
public sealed record Side(Army Troops, Drill Drill, int Walls = 0);

/// <summary>The outcome of one battle. Totals are sampled per round for the report's chart.</summary>
public sealed record BattleResult(bool AttackerWon, int Rounds, Army AttackerLeft, Army DefenderLeft, long[] AttackerCurve, long[] DefenderCurve);

/// <summary>
/// Skirmish's battle rules. Both armies strike in every round, and losses apply at the end of the round.
/// <list type="bullet">
/// <item>Each type has an attack and a health. Infantry is sturdy, cavalry hits hard, and archers are fragile.</item>
/// <item>Infantry beats cavalry, cavalry beats archers, and archers beat infantry. A type deals half again as much
/// damage to the type that it beats, and a quarter less to the type that beats it.</item>
/// <item>Each type spreads its damage over the enemy's types by their numbers, and it aims twice as hard at the type
/// that it beats.</item>
/// <item>Each level of drill adds 8% to one type's attack. Each level of walls takes 6% off the damage that a
/// defender receives.</item>
/// <item>Each side's form for the battle rolls between 80% and 120%, and every strike rolls between 90% and 110%.
/// The defender holds if neither side breaks within 40 rounds.</item>
/// </list>
/// </summary>
public static class Engine
{
    public const int MaxRounds = 40;
    private const double Intensity = 0.08, Strong = 1.5, Weak = 0.75, Focus = 2, DrillStep = 0.08, WallStep = 0.06;

    private static readonly double[] Attack = [10, 15, 13];
    private static readonly double[] Health = [30, 22, 14];

    /// <summary>The type that each type beats: infantry beats cavalry, cavalry beats archers, archers beat infantry.</summary>
    private static readonly int[] Beats = [1, 2, 0];

    public static BattleResult Battle(Side attacker, Side defender, Rng rand, bool curve = false)
    {
        double[] a = [attacker.Troops.Infantry, attacker.Troops.Cavalry, attacker.Troops.Archer];
        double[] d = [defender.Troops.Infantry, defender.Troops.Cavalry, defender.Troops.Archer];
        var curveA = curve ? new List<long> { attacker.Troops.Total } : null;
        var curveB = curve ? new List<long> { defender.Troops.Total } : null;
        var round = 0;
        var lossA = new double[3];
        var lossD = new double[3];
        // Each side's form on the day, between 80% and 120%, so that close battles can go either way.
        var formA = 0.8 + 0.4 * rand.Next();
        var formD = 0.8 + 0.4 * rand.Next();
        while (round < MaxRounds && a.Sum() >= 1 && d.Sum() >= 1)
        {
            round++;
            Array.Clear(lossA);
            Array.Clear(lossD);
            Strike(a, attacker.Drill, d, formA * (1 - WallStep * defender.Walls), rand, lossD);
            Strike(d, defender.Drill, a, formD, rand, lossA);
            for (var t = 0; t < 3; t++)
            {
                a[t] = Math.Max(0, a[t] - lossA[t]);
                d[t] = Math.Max(0, d[t] - lossD[t]);
            }
            curveA?.Add(Whole(a).Total);
            curveB?.Add(Whole(d).Total);
        }
        var left = Whole(a);
        var held = Whole(d);
        return new BattleResult(held.Total == 0 && left.Total > 0, round, left, held, curveA?.ToArray() ?? [], curveB?.ToArray() ?? []);
    }

    private static void Strike(double[] own, Drill drill, double[] foe, double taken, Rng rand, double[] losses)
    {
        for (var t = 0; t < 3; t++)
        {
            if (own[t] < 1) continue;
            // Weigh each enemy type by its numbers, and the type that this one beats twice as much.
            double weights = 0;
            for (var u = 0; u < 3; u++) weights += foe[u] * (Beats[t] == u ? Focus : 1);
            if (weights <= 0) return;
            var damage = own[t] * Attack[t] * (1 + DrillStep * drill[(TroopType)t]) * Intensity * (0.9 + 0.2 * rand.Next()) * taken;
            for (var u = 0; u < 3; u++)
            {
                if (foe[u] <= 0) continue;
                var share = foe[u] * (Beats[t] == u ? Focus : 1) / weights;
                var counter = Beats[t] == u ? Strong : Beats[u] == t ? Weak : 1;
                losses[u] += damage * share * counter / Health[u];
            }
        }
    }

    private static Army Whole(double[] n) => new((long)Math.Ceiling(n[0] - 1e-9), (long)Math.Ceiling(n[1] - 1e-9), (long)Math.Ceiling(n[2] - 1e-9));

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
            left.Add(r.AttackerLeft.Total);
            foeLeft.Add(r.DefenderLeft.Total);
            rounds.Add(r.Rounds);
        }
        var (low, high) = Wilson(wins, draws);
        return new Forecast(attacker.Troops.Total, (double)wins / draws, low, high, Band.Of(left), Band.Of(foeLeft), Band.Of(rounds));
    }

    /// <summary>
    /// The smallest army in the attacker's mix whose win chance reaches <paramref name="target"/>, to within 3%.
    /// Returns null when even twelve times the defender's army falls short.
    /// </summary>
    public static long? SmallestClearing(Func<long, Side> build, Side defender, double target = 0.9, int draws = 48)
    {
        var foe = Math.Max(1, defender.Troops.Total);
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
                // At least one more troop each time: with a defender of 0 or 1 troops, high * 3 / 2 stays at 1 for ever.
                high = Math.Min(top, Math.Max(high + 1, high * 3 / 2));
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
}

/// <summary>The 10th, 50th and 90th percentiles of a set of values.</summary>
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

/// <summary>Mulberry32, a small seeded generator, so a seed always gives the same battle.</summary>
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
