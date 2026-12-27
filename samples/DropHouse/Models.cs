using System.Collections.Immutable;

namespace DropHouse;

public enum PartKind
{
    Ramp,
    Bumper,
    Fan,
    Flipper,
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
