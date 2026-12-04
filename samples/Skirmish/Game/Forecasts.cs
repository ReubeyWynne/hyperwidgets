using System.Collections.Concurrent;
using System.Diagnostics;

namespace Skirmish.Game;

public sealed record ForecastRow(int Percent, Forecast Forecast);

public sealed record ForecastResult(ForecastRow[] Rows, long? Smallest, int Draws, int SearchDraws, TimeSpan Elapsed);

/// <summary>
/// Simulates an attack before the player sends it: seeded battles at three army sizes, then a search for the smallest
/// army that wins 9 times in 10. Results are cached by both armies, because every live render of the panel asks again.
/// </summary>
public sealed class Forecasts
{
    private const int Draws = 300;
    private readonly ConcurrentDictionary<string, Task<ForecastResult>> cache = new();

    public Task<ForecastResult> For(TownView attacker, TownView defender, CancellationToken ct)
    {
        var key = Key(attacker, defender);
        if (cache.Count > 2000) cache.Clear();
        return cache.GetOrAdd(key, _ => Task.Run(() => Compute(attacker, defender), CancellationToken.None)).WaitAsync(ct);
    }

    private static string Key(TownView a, TownView d) =>
        $"{a.Id}:{string.Join(',', a.Troops.Select(r => r.Count))}|{d.Id}:{string.Join(',', d.Troops.Select(r => r.Count))}";

    private static ForecastResult Compute(TownView attacker, TownView defender)
    {
        var started = Stopwatch.GetTimestamp();
        var bonuses = attacker.Bonuses.ForEngine();
        var foe = Side.Prepare(defender.Troops, defender.Bonuses.ForEngine());
        Side Share(double share) => Side.Prepare(attacker.Troops.Select(r => r with { Count = (long)Math.Floor(r.Count * share) }), bonuses);

        var rows = new[] { 25, 50, 100 }.Select(p => new ForecastRow(p, Engine.Fight(Share(p / 100.0), foe, Draws))).ToArray();

        // Scale the whole home mix, so every tier keeps its share.
        var home = Math.Max(1, attacker.Home);
        var searchDraws = 0;
        Side Build(long troops)
        {
            searchDraws += 48;
            return Side.Prepare(attacker.Troops.Select(r => r with { Count = (long)Math.Round(r.Count * (double)troops / home) }), bonuses);
        }
        var smallest = attacker.Home == 0 ? null : Engine.SmallestClearing(Build, foe);
        return new ForecastResult(rows, smallest, Draws, searchDraws, Stopwatch.GetElapsedTime(started));
    }
}
