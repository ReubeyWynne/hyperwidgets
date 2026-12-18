using System.Collections.Immutable;
using static HyperRail.Station;

namespace HyperRail;

public enum Station
{
    Bolton, Wigan, Crescent, Central, Victoria, Rochdale, Stalybridge,
    Liverpool, Trafford, Deansgate, Oxford, Piccadilly, Stockport, Airport, Sheffield
}

public readonly record struct Section(Station From, Station To, int Blocks)
{
    public const int BlockLength = 1200;
    public int Metres => Blocks * BlockLength;
    public Section Reverse => new(To, From, Blocks);
}

public readonly record struct Platform(Station Station, int Number);
public readonly record struct Call(Platform Platform, int Arrival, int Departure);
public sealed record Service(int Id, string Code, ImmutableArray<Call> Calls)
{
    public Station Origin => Calls[0].Platform.Station;
    public Station Destination => Calls[^1].Platform.Station;
}

public static class Timetable
{
    public static readonly ImmutableArray<Section> Sections = [
        new(Bolton, Crescent, 6), new(Wigan, Crescent, 7), new(Crescent, Central, 2),
        new(Central, Victoria, 1), new(Victoria, Rochdale, 7), new(Victoria, Stalybridge, 6),
        new(Crescent, Deansgate, 2), new(Victoria, Deansgate, 3),
        new(Liverpool, Trafford, 9), new(Trafford, Deansgate, 3),
        new(Deansgate, Oxford, 1), new(Oxford, Piccadilly, 1),
        new(Piccadilly, Airport, 7), new(Piccadilly, Stockport, 5),
        new(Piccadilly, Sheffield, 9), new(Piccadilly, Stalybridge, 6)
    ];

    private static readonly Dictionary<(Station, Station), Section> Tracks =
        Sections.SelectMany(s => new[] { s, s.Reverse }).ToDictionary(s => (s.From, s.To));

    public static Section Track(Station from, Station to) => Tracks[(from, to)];

    private sealed record Pattern(string Prefix, int Offset, int Interval, params Station[] Stops);

    private static readonly Pattern[] Patterns = [
        new("1P", 0, 900, Bolton, Crescent, Deansgate, Oxford, Piccadilly, Airport),
        new("2F", 90, 900, Liverpool, Trafford, Deansgate, Oxford, Piccadilly, Stockport),
        new("1A", 280, 900, Rochdale, Victoria, Deansgate, Oxford, Piccadilly, Airport),
        new("2W", 85, 600, Wigan, Crescent, Central, Victoria, Rochdale),
        new("2B", 365, 600, Bolton, Crescent, Central, Victoria, Stalybridge),
        new("1S", 10, 600, Piccadilly, Sheffield),
        new("2K", 132, 450, Piccadilly, Stockport),
        new("2T", 250, 600, Piccadilly, Stalybridge),
        new("2R", 220, 900, Victoria, Rochdale),
        new("2L", 470, 900, Liverpool, Trafford, Deansgate, Oxford)
    ];

    private static readonly ImmutableArray<ImmutableArray<Platform>> Paths =
        [.. Patterns.SelectMany(pattern => new[] { Plan(pattern, false), Plan(pattern, true) })];

    private static ImmutableArray<Platform> Plan(Pattern pattern, bool reverse)
    {
        var stops = reverse ? pattern.Stops.Reverse().ToArray() : pattern.Stops;
        return [.. stops.Select(s => new Platform(s, Number(s, reverse, stops[0], stops[^1])))];
    }

    public static readonly ImmutableArray<(Platform From, Platform To)> Connections =
        [.. Paths.SelectMany(path => path.Zip(path.Skip(1))).Distinct()];

    private static int Number(Station station, bool reverse, Station origin, Station end)
    {
        var pair = station switch
        {
            Piccadilly when origin == Piccadilly || end == Piccadilly =>
                origin == Stockport || end == Stockport ? 7 :
                origin == Sheffield || end == Sheffield ? 3 : 1,
            Piccadilly => 13,
            Victoria when origin == Victoria || end == Victoria => 1,
            Victoria when origin == Airport || end == Airport => 3,
            Victoria => 5,
            Oxford when origin == Oxford || end == Oxford => 3,
            _ => 1
        };
        if (station == Rochdale && (origin == Airport || end == Airport)) reverse = !reverse;
        return pair + (reverse ? 1 : 0);
    }

    internal static IEnumerable<(Service Train, int Late)> StartingAt(int second)
    {
        for (int i = 0; i < Patterns.Length; i++)
        {
            var pattern = Patterns[i];
            for (int direction = 0; direction < 2; direction++)
            {
                var offset = pattern.Offset + direction * 193;
                if (second < offset || (second - offset) % pattern.Interval != 0) continue;
                int run = (second - offset) / pattern.Interval;
                int id = 1 + (run * Patterns.Length + i) * 2 + direction;
                var stations = Paths[2 * i + direction];
                var calls = ImmutableArray.CreateBuilder<Call>(stations.Length);
                int arrival = second;
                for (int j = 0; j < stations.Length; j++)
                {
                    var station = stations[j].Station;
                    int depart = arrival + (j == stations.Length - 1 ? 0 : station is Victoria or Piccadilly ? 75 : 45);
                    calls.Add(new(stations[j], arrival, depart));
                    if (j + 1 < stations.Length)
                        arrival = depart + Track(station, stations[j + 1].Station).Metres / Railway.Cruise + 25;
                }
                var code = $"{pattern.Prefix}{(2 * run + direction) % 100:00}";
                int late = (id * 37 % 17) switch { 0 => 300, 3 or 7 => 135, 4 or 12 => 65, _ => 0 };
                yield return (new(id, code, calls.MoveToImmutable()), late);
            }
        }
    }
}
