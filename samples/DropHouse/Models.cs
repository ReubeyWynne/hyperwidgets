using System.Collections.Immutable;

namespace DropHouse;

public enum PartKind
{
    Ramp,
    Bumper,
    Fan,
    Flipper,
    Peg,
    Springboard,
    Conveyor,
    Magnet,
}

public sealed record TowerPart(
    int Id,
    PartKind Kind,
    double X,
    double Y,
    double AngleDeg,
    double Length,
    string OwnerId,
    string OwnerLabel,
    long TiredUntilMs,
    long ActiveUntilMs,
    long LastPokeMs);

public sealed record Floor(
    int Id,
    int Index,
    double EntryX,
    double ExitX,
    double BellX,
    double BellY,
    string OwnerId,
    string OwnerLabel,
    bool IsSeeded,
    int JamStreak,
    long BypassUntilMs,
    long BellLitUntilMs,
    ImmutableArray<TowerPart> Parts);

public sealed record Marble(
    int Id,
    int FloorIndex,
    double X,
    double Y,
    double Vx,
    double Vy,
    int StyleIndex,
    double SpinDeg,
    int Score,
    int BellsHit,
    ImmutableArray<string> TouchedBuilders,
    ImmutableHashSet<int> HitBellFloors,
    long StartedAtMs,
    long LastMovedAtMs,
    double AnchorX,
    double AnchorY);

public sealed record HitEvent(
    long Seq,
    int FloorIndex,
    double X,
    double Y,
    string Word,
    string Sfx,
    int PitchStep);

public sealed record RunCredit(
    int Score,
    int FloorsCleared,
    int BellsHit,
    long DurationMs,
    ImmutableArray<string> Builders);

public sealed record LiveDragOverride(
    int FloorId,
    int PartId,
    double X,
    double Y,
    double AngleDeg);

public sealed record TowerSnapshot(
    long StructuralRev,
    long FrameRev,
    long NowMs,
    int Visitors,
    int RunsCompleted,
    RunCredit? LastRun,
    RunCredit? BestRun,
    ImmutableArray<Floor> Floors,
    ImmutableArray<Marble> Marbles,
    ImmutableArray<HitEvent> RecentHits,
    ImmutableArray<LiveDragOverride> LiveDragOverrides);

/// <summary>The comic words that a hit shows. The page draws one text for each, so a new word needs both a constant here and a place in <see cref="All"/>.</summary>
public static class HitWord
{
    public const string Boing = "BOING!";
    public const string Kronk = "KRONK!";
    public const string Fwoosh = "FWOOSH!";
    public const string Ding = "DING!";
    public const string Tired = "TIRED!";
    public const string Jammed = "JAMMED!";
    public const string Goal = "GOAL!";

    public static readonly string[] All = [Boing, Kronk, Fwoosh, Ding, Tired, Jammed, Goal];
}

/// <summary>The sound names that a hit sends. <c>drophouse-sfx.js</c> has one voice for each, and a test keeps both lists equal.</summary>
public static class HitSfx
{
    public const string Boing = "boing";
    public const string Kronk = "kronk";
    public const string Whoosh = "whoosh";
    public const string Ding = "ding";
    public const string Tired = "tired";
    public const string Jam = "jam";
    public const string Goal = "goal";

    public static readonly string[] All = [Boing, Kronk, Whoosh, Ding, Tired, Jam, Goal];
}
