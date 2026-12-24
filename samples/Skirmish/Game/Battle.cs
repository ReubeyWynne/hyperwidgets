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

    internal readonly record struct BattleOutcome(bool AttackerWon, int Rounds, Army AttackerLeft, Army DefenderLeft);

    internal struct RngState(uint seed)
    {
        private uint state = seed;

        public readonly uint Current => state;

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

    public static BattleResult Battle(Side attacker, Side defender, Rng rand, bool curve = false)
    {
        var curveA = curve ? new List<long>(MaxRounds + 1) { attacker.Troops.Total } : null;
        var curveB = curve ? new List<long>(MaxRounds + 1) { defender.Troops.Total } : null;
        var state = new RngState(rand.State);
        var outcome = FightOne(attacker, defender, ref state, curveA, curveB);
        rand.State = state.Current;
        return new BattleResult(outcome.AttackerWon, outcome.Rounds, outcome.AttackerLeft, outcome.DefenderLeft, curveA?.ToArray() ?? [], curveB?.ToArray() ?? []);
    }

    internal static BattleOutcome FightOne(Side attacker, Side defender, ref RngState rand, List<long>? curveA = null, List<long>? curveB = null)
    {
        double a0 = attacker.Troops.Infantry, a1 = attacker.Troops.Cavalry, a2 = attacker.Troops.Archer;
        double d0 = defender.Troops.Infantry, d1 = defender.Troops.Cavalry, d2 = defender.Troops.Archer;
        var round = 0;
        // Each side's form on the day, between 80% and 120%, so that close battles can go either way.
        var formA = 0.8 + 0.4 * rand.Next();
        var formD = 0.8 + 0.4 * rand.Next();
        var takenD = formA * (1 - WallStep * defender.Walls);
        var attDrill = attacker.Drill;
        var defDrill = defender.Drill;
        while (round < MaxRounds && (a0 + a1 + a2) >= 1 && (d0 + d1 + d2) >= 1)
        {
            round++;
            double lossD0 = 0, lossD1 = 0, lossD2 = 0;
            double lossA0 = 0, lossA1 = 0, lossA2 = 0;
            Strike(a0, a1, a2, attDrill, d0, d1, d2, takenD, ref rand, ref lossD0, ref lossD1, ref lossD2);
            Strike(d0, d1, d2, defDrill, a0, a1, a2, formD, ref rand, ref lossA0, ref lossA1, ref lossA2);
            a0 = Math.Max(0, a0 - lossA0);
            a1 = Math.Max(0, a1 - lossA1);
            a2 = Math.Max(0, a2 - lossA2);
            d0 = Math.Max(0, d0 - lossD0);
            d1 = Math.Max(0, d1 - lossD1);
            d2 = Math.Max(0, d2 - lossD2);
            if (curveA is not null) curveA.Add(Whole(a0, a1, a2).Total);
            if (curveB is not null) curveB.Add(Whole(d0, d1, d2).Total);
        }
        var left = Whole(a0, a1, a2);
        var held = Whole(d0, d1, d2);
        return new BattleOutcome(held.Total == 0 && left.Total > 0, round, left, held);
    }

    private static void Strike(
        double own0, double own1, double own2, Drill drill,
        double foe0, double foe1, double foe2, double taken,
        ref RngState rand, ref double loss0, ref double loss1, ref double loss2)
    {
        if (own0 >= 1)
        {
            var weights = foe0 + foe1 * Focus + foe2;
            if (weights <= 0) return;
            var damage = own0 * Attack[0] * (1 + DrillStep * drill.Infantry) * Intensity * (0.9 + 0.2 * rand.Next()) * taken;
            if (foe0 > 0) loss0 += damage * (foe0 / weights) / Health[0];
            if (foe1 > 0) loss1 += damage * (foe1 * Focus / weights) * Strong / Health[1];
            if (foe2 > 0) loss2 += damage * (foe2 / weights) * Weak / Health[2];
        }
        if (own1 >= 1)
        {
            var weights = foe0 + foe1 + foe2 * Focus;
            if (weights <= 0) return;
            var damage = own1 * Attack[1] * (1 + DrillStep * drill.Cavalry) * Intensity * (0.9 + 0.2 * rand.Next()) * taken;
            if (foe0 > 0) loss0 += damage * (foe0 / weights) * Weak / Health[0];
            if (foe1 > 0) loss1 += damage * (foe1 / weights) / Health[1];
            if (foe2 > 0) loss2 += damage * (foe2 * Focus / weights) * Strong / Health[2];
        }
        if (own2 >= 1)
        {
            var weights = foe0 * Focus + foe1 + foe2;
            if (weights <= 0) return;
            var damage = own2 * Attack[2] * (1 + DrillStep * drill.Archer) * Intensity * (0.9 + 0.2 * rand.Next()) * taken;
            if (foe0 > 0) loss0 += damage * (foe0 * Focus / weights) * Strong / Health[0];
            if (foe1 > 0) loss1 += damage * (foe1 / weights) * Weak / Health[1];
            if (foe2 > 0) loss2 += damage * (foe2 / weights) / Health[2];
        }
    }

    private static Army Whole(double n0, double n1, double n2) =>
        new((long)Math.Ceiling(n0 - 1e-9), (long)Math.Ceiling(n1 - 1e-9), (long)Math.Ceiling(n2 - 1e-9));

    /// <summary>Many seeded battles. Draw i always uses the same seed, so two army sizes face the same dice.</summary>
    public static Forecast Fight(Side attacker, Side defender, int draws = 200, uint seed = 1)
    {
        var wins = 0;
        var left = new List<long>(draws);
        var foeLeft = new List<long>(draws);
        var rounds = new List<long>(draws);
        for (var i = 0; i < draws; i++)
        {
            var rng = new RngState(seed + (uint)(i + 1) * 7919);
            var r = FightOne(attacker, defender, ref rng);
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

    internal uint State
    {
        get => state;
        set => state = value;
    }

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
