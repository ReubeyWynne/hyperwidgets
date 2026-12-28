using System.Collections.Immutable;

namespace DropHouse;

/// <summary>Thread-safe, TimeProvider-driven 60 Hz physics simulation for Drop House.</summary>
public sealed class DropHouseWorld
{
    private readonly TimeProvider time;
    private readonly Lock sync = new();

    private readonly List<MutableFloor> floors = [];
    private readonly List<MutableMarble> marbles = [];
    private readonly List<HitEvent> recentHits = [];
    private readonly Dictionary<(int FloorId, int PartId), List<long>> hitTimes = [];
    private readonly Dictionary<(int FloorId, int PartId), LiveDragOverride> liveDrags = [];
    private readonly Dictionary<(int FloorId, int PartId), long> lastFanWhoosh = [];

    private int nextFloorId = 1;
    private int nextPartId = 1;
    private int nextMarbleId = 1;
    private long nextHitSeq = 1;
    private long structuralRev = 1;
    private long frameRev = 1;
    private int visitors;
    private int runsCompleted;
    private RunCredit? lastRun;
    private RunCredit? bestRun;

    private long simMs;
    private double accumulator;
    private long lastSpawnMs;
    private long nextRespawnAtMs;

    private sealed class MutablePart
    {
        public required int Id { get; init; }
        public required PartKind Kind { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double AngleDeg { get; set; }
        public double Length { get; init; }
        public required string OwnerId { get; set; }
        public required string OwnerLabel { get; set; }
        public long TiredUntilMs { get; set; }
        public long ActiveUntilMs { get; set; }
        public long LastPokeMs { get; set; }

        public TowerPart Freeze() => new(Id, Kind, X, Y, AngleDeg, Length, OwnerId, OwnerLabel, TiredUntilMs, ActiveUntilMs, LastPokeMs);
    }

    private sealed class MutableFloor
    {
        public required int Id { get; init; }
        public int Index { get; set; }
        public double EntryX { get; set; }
        public double ExitX { get; set; }
        public double BellX { get; set; }
        public double BellY { get; set; }
        public required string OwnerId { get; set; }
        public required string OwnerLabel { get; set; }
        public bool IsSeeded { get; set; }
        public int JamStreak { get; set; }
        public long BypassUntilMs { get; set; }
        public long BellLitUntilMs { get; set; }
        public long LastUsedMs { get; set; }
        public List<MutablePart> Parts { get; } = [];

        public Floor Freeze() => new(
            Id, Index, EntryX, ExitX, BellX, BellY, OwnerId, OwnerLabel, IsSeeded, JamStreak, BypassUntilMs, BellLitUntilMs,
            Parts.Select(p => p.Freeze()).ToImmutableArray());
    }

    private sealed class MutableMarble
    {
        public required int Id { get; init; }
        public int FloorIndex { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public int StyleIndex { get; init; }
        public double SpinDeg { get; set; }
        public int Score { get; set; }
        public int BellsHit { get; set; }
        public List<string> TouchedBuilders { get; } = [];
        public HashSet<int> HitBellFloors { get; } = [];
        public long StartedAtMs { get; init; }
        public long LastMovedAtMs { get; set; }
        public double AnchorX { get; set; }
        public double AnchorY { get; set; }

        public void TouchBuilder(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return;
            if (!TouchedBuilders.Contains(label))
                TouchedBuilders.Add(label);
        }

        public Marble Freeze() => new(
            Id, FloorIndex, X, Y, Vx, Vy, StyleIndex, SpinDeg, Score, BellsHit,
            TouchedBuilders.ToImmutableArray(), HitBellFloors.ToImmutableHashSet(),
            StartedAtMs, LastMovedAtMs, AnchorX, AnchorY);
    }

    public DropHouseWorld(TimeProvider time)
    {
        this.time = time;
        simMs = NowMsCore();
        SeedStarterFloors();
        SpawnMarbleLocked(simMs);
    }

    private long NowMsCore() => time.GetUtcNow().ToUnixTimeMilliseconds();

    public TowerSnapshot Read()
    {
        lock (sync)
        {
            AdvanceLocked(NowMsCore());
            return SnapshotLocked();
        }
    }

    public int RegisterVisitor()
    {
        lock (sync)
        {
            AdvanceLocked(NowMsCore());
            visitors++;
            frameRev++;
            return visitors;
        }
    }

    public static string SanitizeHandle(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "guest";
        var cleaned = raw.Trim().TrimStart('@');
        var chars = cleaned
            .Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            .Take(14)
            .ToArray();
        return chars.Length == 0 ? "guest" : new string(chars);
    }

    public (Floor Floor, bool Created, TowerSnapshot Snapshot) ClaimOrAddFloor(string visitorId, string? handle)
    {
        var label = "@" + SanitizeHandle(handle);
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            var (floor, created) = ClaimOrAddFloorLocked(visitorId, label, now);
            return (floor, created, SnapshotLocked());
        }
    }

    /// <summary>Claims or creates a floor without copying a whole-world snapshot for command responses.</summary>
    public (Floor Floor, bool Created) ClaimOrAddFloorLive(string visitorId, string? handle)
    {
        var label = "@" + SanitizeHandle(handle);
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return ClaimOrAddFloorLocked(visitorId, label, now);
        }
    }

    private (Floor Floor, bool Created) ClaimOrAddFloorLocked(string visitorId, string label, long now)
    {
        var existing = floors.FirstOrDefault(f => f.OwnerId == visitorId && !f.IsSeeded);
        if (existing is not null)
        {
            existing.LastUsedMs = now;
            return (existing.Freeze(), false);
        }

        MutableFloor target;
        if (floors.Count >= TowerConstants.MaxFloors)
        {
            target = floors
                .Where(f => !f.IsSeeded)
                .OrderByDescending(f => f.JamStreak >= TowerConstants.JamClaimThreshold)
                .ThenBy(f => f.LastUsedMs)
                .FirstOrDefault() ?? floors[^1];

            foreach (var p in target.Parts)
            {
                hitTimes.Remove((target.Id, p.Id));
                liveDrags.Remove((target.Id, p.Id));
                lastFanWhoosh.Remove((target.Id, p.Id));
            }
            target.Parts.Clear();
            target.OwnerId = visitorId;
            target.OwnerLabel = label;
            target.IsSeeded = false;
            target.JamStreak = 0;
            target.BypassUntilMs = 0;
            target.BellLitUntilMs = 0;
            target.LastUsedMs = now;
            var starterAngle = target.EntryX < target.ExitX ? 18 : -18;
            var midX = (target.EntryX + target.ExitX) * 0.5;
            target.Parts.Add(NewPart(PartKind.Ramp, midX, 118, starterAngle, visitorId, label));
        }
        else
        {
            var prev = floors[^1];
            var entryX = prev.ExitX;
            var exitX = PickDifferentSlot(entryX, floors.Count);
            var bellX = PickBellX(entryX, exitX);
            var bellY = 122 + (floors.Count % 3) * 14;
            target = new MutableFloor
            {
                Id = nextFloorId++, Index = floors.Count, EntryX = entryX, ExitX = exitX,
                BellX = bellX, BellY = bellY, OwnerId = visitorId, OwnerLabel = label,
                IsSeeded = false, LastUsedMs = now,
            };
            var starterAngle = entryX < exitX ? 20 : -20;
            target.Parts.Add(NewPart(PartKind.Ramp, entryX + (exitX > entryX ? 34 : -34), 104, starterAngle, visitorId, label));
            floors.Add(target);
        }

        structuralRev++;
        frameRev++;
        return (target.Freeze(), true);
    }

    public (bool Claimed, TowerSnapshot Snapshot) ClaimJammedFloor(int floorId, string visitorId, string? handle)
    {
        var label = "@" + SanitizeHandle(handle);
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return (ClaimJammedFloorLocked(floorId, visitorId, label, now), SnapshotLocked());
        }
    }

    public bool TryClaimJammedFloor(int floorId, string visitorId, string? handle)
    {
        var label = "@" + SanitizeHandle(handle);
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return ClaimJammedFloorLocked(floorId, visitorId, label, now);
        }
    }

    private bool ClaimJammedFloorLocked(int floorId, string visitorId, string label, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        if (floor is null || floor.JamStreak < TowerConstants.JamClaimThreshold)
            return false;
        foreach (var old in floors.Where(f => f.OwnerId == visitorId && !f.IsSeeded && f.Id != floorId))
            old.OwnerId = $"open-{old.Id}";
        floor.OwnerId = visitorId;
        floor.OwnerLabel = label;
        floor.IsSeeded = false;
        floor.JamStreak = 0;
        floor.LastUsedMs = now;
        foreach (var p in floor.Parts)
        {
            p.OwnerId = visitorId;
            p.OwnerLabel = label;
        }
        structuralRev++;
        frameRev++;
        return true;
    }

    public (TowerPart? Part, TowerSnapshot Snapshot) AddPart(int floorId, string visitorId, PartKind kind, double x, double y, double angleDeg)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            var part = AddPartLocked(floorId, visitorId, kind, x, y, angleDeg, now);
            return (part, SnapshotLocked());
        }
    }

    public bool TryAddPart(int floorId, string visitorId, PartKind kind, double x, double y, double angleDeg, out TowerPart? part)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            part = AddPartLocked(floorId, visitorId, kind, x, y, angleDeg, now);
            return part is not null;
        }
    }

    public int GetPartCount(int floorId)
    {
        lock (sync)
            return floors.FirstOrDefault(f => f.Id == floorId)?.Parts.Count ?? 0;
    }

    private TowerPart? AddPartLocked(int floorId, string visitorId, PartKind kind, double x, double y, double angleDeg, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        if (floor is null || floor.OwnerId != visitorId || floor.Parts.Count >= TowerConstants.MaxPartsPerFloor)
            return null;
        var (cx, cy) = ClampPartPosition(floor, kind, x, y);
        var part = NewPart(kind, cx, cy, NormalizeAngle(angleDeg), visitorId, floor.OwnerLabel);
        floor.Parts.Add(part);
        floor.LastUsedMs = now;
        floor.JamStreak = 0;
        structuralRev++;
        frameRev++;
        return part.Freeze();
    }

    public (bool Updated, TowerSnapshot Snapshot) RotatePartBy(int floorId, int partId, string visitorId, double deltaDeg)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return (RotatePartByLocked(floorId, partId, visitorId, deltaDeg, now), SnapshotLocked());
        }
    }

    public bool TryRotatePartBy(int floorId, int partId, string visitorId, double deltaDeg)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return RotatePartByLocked(floorId, partId, visitorId, deltaDeg, now);
        }
    }

    private bool RotatePartByLocked(int floorId, int partId, string visitorId, double deltaDeg, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        var part = floor?.Parts.FirstOrDefault(p => p.Id == partId);
        if (floor is null || part is null || floor.OwnerId != visitorId) return false;
        part.AngleDeg = NormalizeAngle(part.AngleDeg + deltaDeg);
        floor.LastUsedMs = now;
        floor.JamStreak = 0;
        liveDrags.Remove((floor.Id, part.Id));
        structuralRev++;
        frameRev++;
        return true;
    }

    public (bool Updated, TowerSnapshot Snapshot) MovePart(int floorId, int partId, string visitorId, double x, double y, double angleDeg, bool commit)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return (MovePartLocked(floorId, partId, visitorId, x, y, angleDeg, commit, now), SnapshotLocked());
        }
    }

    public bool TryMovePart(int floorId, int partId, string visitorId, double x, double y, double angleDeg, bool commit)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return MovePartLocked(floorId, partId, visitorId, x, y, angleDeg, commit, now);
        }
    }

    private bool MovePartLocked(int floorId, int partId, string visitorId, double x, double y, double angleDeg, bool commit, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        var part = floor?.Parts.FirstOrDefault(p => p.Id == partId);
        if (floor is null || part is null || floor.OwnerId != visitorId) return false;
        var (cx, cy) = ClampPartPosition(floor, part.Kind, x, y);
        var angle = NormalizeAngle(angleDeg);
        var dx = cx - part.X;
        var dy = cy - part.Y;
        part.X = cx;
        part.Y = cy;
        part.AngleDeg = angle;
        floor.LastUsedMs = now;
        NudgeOverlappingMarbles(floor.Index, part, dx, dy);
        if (commit)
        {
            liveDrags.Remove((floor.Id, part.Id));
            floor.JamStreak = 0;
            structuralRev++;
        }
        else
            liveDrags[(floor.Id, part.Id)] = new LiveDragOverride(floor.Id, part.Id, cx, cy, angle);
        frameRev++;
        return true;
    }

    public (bool Deleted, TowerSnapshot Snapshot) DeletePart(int floorId, int partId, string visitorId)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return (DeletePartLocked(floorId, partId, visitorId, now), SnapshotLocked());
        }
    }

    public bool TryDeletePart(int floorId, int partId, string visitorId)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return DeletePartLocked(floorId, partId, visitorId, now);
        }
    }

    private bool DeletePartLocked(int floorId, int partId, string visitorId, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        if (floor is null || floor.OwnerId != visitorId) return false;
        if (floor.Parts.RemoveAll(p => p.Id == partId) == 0) return false;
        hitTimes.Remove((floor.Id, partId));
        liveDrags.Remove((floor.Id, partId));
        lastFanWhoosh.Remove((floor.Id, partId));
        floor.LastUsedMs = now;
        structuralRev++;
        frameRev++;
        return true;
    }

    public (bool Poked, TowerSnapshot Snapshot) PokePart(int floorId, int partId, string visitorId)
    {
        _ = visitorId;
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return (PokePartLocked(floorId, partId, now), SnapshotLocked());
        }
    }

    public bool TryPokePart(int floorId, int partId)
    {
        lock (sync)
        {
            var now = NowMsCore();
            AdvanceLocked(now);
            return PokePartLocked(floorId, partId, now);
        }
    }

    private bool PokePartLocked(int floorId, int partId, long now)
    {
        var floor = floors.FirstOrDefault(f => f.Id == floorId);
        var part = floor?.Parts.FirstOrDefault(p => p.Id == partId);
        if (floor is null || part is null || part.Kind is not (PartKind.Flipper or PartKind.Fan)
            || now - part.LastPokeMs < TowerConstants.PokeCooldownMs)
            return false;
        part.LastPokeMs = now;
        if (part.Kind == PartKind.Flipper)
        {
            part.ActiveUntilMs = now + TowerConstants.ActiveFlipperMs;
            EmitHitLocked(floor.Index, part.X, part.Y - 18, HitWord.Kronk, HitSfx.Kronk, floor.Index % 5);
            ApplyFlipperKickToNearbyMarbles(floor, part, now);
        }
        else
        {
            part.ActiveUntilMs = now + TowerConstants.ActiveFanBoostMs;
            EmitHitLocked(floor.Index, part.X, part.Y - 16, HitWord.Fwoosh, HitSfx.Whoosh, floor.Index % 5);
        }
        frameRev++;
        return true;
    }

    public (string Handle, TowerSnapshot Snapshot) SetHandle(string visitorId, string? rawHandle)
    {
        var clean = SanitizeHandle(rawHandle);
        var label = "@" + clean;
        lock (sync)
        {
            AdvanceLocked(NowMsCore());
            SetHandleLocked(visitorId, label);
            return (label, SnapshotLocked());
        }
    }

    public string SetHandleLive(string visitorId, string? rawHandle)
    {
        var label = "@" + SanitizeHandle(rawHandle);
        lock (sync)
        {
            AdvanceLocked(NowMsCore());
            SetHandleLocked(visitorId, label);
            return label;
        }
    }

    private void SetHandleLocked(string visitorId, string label)
    {
        var changed = false;
        foreach (var floor in floors.Where(f => f.OwnerId == visitorId))
        {
            floor.OwnerLabel = label;
            foreach (var part in floor.Parts) part.OwnerLabel = label;
            changed = true;
        }
        if (changed)
        {
            structuralRev++;
            frameRev++;
        }
    }

    private void SeedStarterFloors()
    {
        // Floor 1 (@deyci): entry 86 -> ramp right -> bell (248, 128) -> bumper -> ramp -> exit 304.
        var f1 = new MutableFloor
        {
            Id = nextFloorId++,
            Index = 0,
            EntryX = 86,
            ExitX = 304,
            BellX = 248,
            BellY = 128,
            OwnerId = "seed-deyci",
            OwnerLabel = "@deyci",
            IsSeeded = true,
            LastUsedMs = simMs,
        };
        f1.Parts.Add(NewPart(PartKind.Ramp, 118, 92, 20, "seed-deyci", "@deyci", 120));
        f1.Parts.Add(NewPart(PartKind.Bumper, 342, 148, 0, "seed-deyci", "@deyci"));
        f1.Parts.Add(NewPart(PartKind.Ramp, 148, 210, 15, "seed-deyci", "@deyci", 250));
        f1.Parts.Add(NewPart(PartKind.Ramp, 356, 204, -28, "seed-deyci", "@deyci", 72));
        floors.Add(f1);

        // Floor 2 (@mira): entry 304 -> ramp left -> fan boost left -> bell (140, 126) -> flipper/ramp -> exit 195.
        var f2 = new MutableFloor
        {
            Id = nextFloorId++,
            Index = 1,
            EntryX = 304,
            ExitX = 195,
            BellX = 140,
            BellY = 126,
            OwnerId = "seed-mira",
            OwnerLabel = "@mira",
            IsSeeded = true,
            LastUsedMs = simMs,
        };
        f2.Parts.Add(NewPart(PartKind.Ramp, 272, 92, -20, "seed-mira", "@mira", 120));
        f2.Parts.Add(NewPart(PartKind.Fan, 336, 156, 180, "seed-mira", "@mira"));
        f2.Parts.Add(NewPart(PartKind.Flipper, 82, 174, 14, "seed-mira", "@mira", 66));
        f2.Parts.Add(NewPart(PartKind.Ramp, 86, 224, 15, "seed-mira", "@mira", 158));
        f2.Parts.Add(NewPart(PartKind.Ramp, 306, 224, -15, "seed-mira", "@mira", 158));
        floors.Add(f2);

        // Floor 3 (@sam): entry 195 -> ramp left -> bell (114, 124) -> bumper -> ramp funnel -> exit 86.
        var f3 = new MutableFloor
        {
            Id = nextFloorId++,
            Index = 2,
            EntryX = 195,
            ExitX = 86,
            BellX = 114,
            BellY = 124,
            OwnerId = "seed-sam",
            OwnerLabel = "@sam",
            IsSeeded = true,
            LastUsedMs = simMs,
        };
        f3.Parts.Add(NewPart(PartKind.Ramp, 178, 92, -22, "seed-sam", "@sam", 114));
        f3.Parts.Add(NewPart(PartKind.Bumper, 44, 166, 0, "seed-sam", "@sam"));
        f3.Parts.Add(NewPart(PartKind.Ramp, 248, 212, -15, "seed-sam", "@sam", 260));
        f3.Parts.Add(NewPart(PartKind.Ramp, 36, 232, 20, "seed-sam", "@sam", 62));
        floors.Add(f3);
    }

    private MutablePart NewPart(PartKind kind, double x, double y, double angleDeg, string ownerId, string ownerLabel, double? lengthOverride = null) =>
        new()
        {
            Id = nextPartId++,
            Kind = kind,
            X = x,
            Y = y,
            AngleDeg = angleDeg,
            Length = lengthOverride ?? kind switch
            {
                PartKind.Flipper => TowerConstants.FlipperLength,
                PartKind.Springboard => TowerConstants.SpringLength,
                PartKind.Conveyor => TowerConstants.ConveyorLength,
                _ => TowerConstants.RampDefaultLength,
            },
            OwnerId = ownerId,
            OwnerLabel = ownerLabel,
        };

    private static double PickDifferentSlot(double previous, int seed)
    {
        var candidates = TowerConstants.ChuteSlots.Where(s => Math.Abs(s - previous) > 1).ToArray();
        return candidates[Math.Abs(seed) % candidates.Length];
    }

    private static double PickBellX(double entryX, double exitX)
    {
        var mid = (entryX + exitX) * 0.5;
        return Math.Clamp(mid + (exitX > entryX ? 18 : -18), 64, TowerConstants.FloorWidth - 64);
    }

    private static (double X, double Y) ClampPartPosition(MutableFloor floor, PartKind kind, double x, double y)
    {
        if (!double.IsFinite(x)) x = TowerConstants.FloorWidth * 0.5;
        if (!double.IsFinite(y)) y = TowerConstants.FloorHeight * 0.5;

        var padX = kind switch
        {
            PartKind.Bumper => TowerConstants.WallThickness + TowerConstants.BumperRadius + 4,
            PartKind.Fan => TowerConstants.WallThickness + TowerConstants.FanRadius + 6,
            PartKind.Peg => TowerConstants.WallThickness + TowerConstants.PegRadius + 4,
            PartKind.Magnet => TowerConstants.WallThickness + TowerConstants.MagnetBodyRadius + 6,
            _ => 34.0,
        };
        var padY = kind switch
        {
            PartKind.Bumper => TowerConstants.WallThickness + TowerConstants.BumperRadius + 4,
            PartKind.Fan => TowerConstants.WallThickness + TowerConstants.FanRadius + 6,
            PartKind.Peg => TowerConstants.WallThickness + TowerConstants.PegRadius + 4,
            PartKind.Magnet => TowerConstants.WallThickness + TowerConstants.MagnetBodyRadius + 6,
            _ => 34.0,
        };

        var cx = Math.Clamp(x, padX, TowerConstants.FloorWidth - padX);
        var cy = Math.Clamp(y, padY, TowerConstants.FloorHeight - padY);

        // Keep entry chute opening clear.
        if (cy < 54 && Math.Abs(cx - floor.EntryX) < 38)
            cy = 58;

        // Keep exit chute mouth clear.
        if (cy > TowerConstants.FloorHeight - 48 && Math.Abs(cx - floor.ExitX) < 38)
            cy = TowerConstants.FloorHeight - 52;

        return (cx, cy);
    }

    private static double NormalizeAngle(double deg)
    {
        if (!double.IsFinite(deg)) return 0;
        var a = deg % 360.0;
        if (a > 180.0) a -= 360.0;
        if (a < -180.0) a += 360.0;
        return a;
    }

    private void AdvanceLocked(long nowMs)
    {
        if (nowMs <= simMs) return;
        var elapsed = Math.Min((nowMs - simMs) / 1000.0, TowerConstants.MaxCatchUpSeconds);
        simMs = nowMs;
        accumulator += elapsed;

        var stepped = false;
        while (accumulator >= TowerConstants.StepDt)
        {
            StepPhysicsLocked(TowerConstants.StepDt, nowMs);
            accumulator -= TowerConstants.StepDt;
            stepped = true;
        }

        // Maintain staggered marbles.
        var targetCount = Math.Clamp(1 + (floors.Count - 1) / 4, 1, TowerConstants.MaxLiveMarbles);
        if (marbles.Count == 0 && nowMs >= nextRespawnAtMs)
        {
            SpawnMarbleLocked(nowMs);
            stepped = true;
        }
        else if (marbles.Count < targetCount && nowMs - lastSpawnMs >= (long)(TowerConstants.StaggerSeconds * 1000))
        {
            SpawnMarbleLocked(nowMs);
            stepped = true;
        }

        if (stepped)
            frameRev++;
    }

    private void SpawnMarbleLocked(long nowMs)
    {
        var first = floors[0];
        var m = new MutableMarble
        {
            Id = nextMarbleId++,
            FloorIndex = 0,
            X = first.EntryX,
            Y = 18,
            Vx = 0,
            Vy = 95,
            StyleIndex = (nextMarbleId - 1) % 8,
            StartedAtMs = nowMs,
            LastMovedAtMs = nowMs,
            AnchorX = first.EntryX,
            AnchorY = 18,
        };
        m.TouchBuilder(first.OwnerLabel);
        marbles.Add(m);
        lastSpawnMs = nowMs;
    }

    private void StepPhysicsLocked(double dt, long nowMs)
    {
        for (var i = marbles.Count - 1; i >= 0; i--)
        {
            var m = marbles[i];
            if (m.FloorIndex < 0 || m.FloorIndex >= floors.Count)
            {
                marbles.RemoveAt(i);
                continue;
            }

            var floor = floors[m.FloorIndex];
            m.TouchBuilder(floor.OwnerLabel);

            // Gravity + air drag.
            m.Vy += TowerConstants.Gravity * dt;
            m.Vx *= 0.998;
            m.Vy *= 0.999;

            // Fan wind forces.
            foreach (var part in floor.Parts)
            {
                if (part.Kind == PartKind.Fan) ApplyFanWind(m, floor, part, dt, nowMs);
                else if (part.Kind == PartKind.Magnet) ApplyMagnetPull(m, part, dt, nowMs);
            }

            ClampMarbleSpeed(m);

            m.X += m.Vx * dt;
            m.Y += m.Vy * dt;
            m.SpinDeg = (m.SpinDeg + m.Vx * dt * 2.4) % 360.0;

            // Part collisions.
            foreach (var part in floor.Parts)
            {
                switch (part.Kind)
                {
                    case PartKind.Ramp:
                        CollideSegment(m, part.X, part.Y, part.AngleDeg, part.Length, TowerConstants.RampHalfThickness, restitution: 0.50, tangentialDamp: 0.992);
                        break;
                    case PartKind.Bumper:
                        CollideBumper(m, floor, part, nowMs);
                        break;
                    case PartKind.Fan:
                        CollideCircleSolid(m, part.X, part.Y, TowerConstants.FanRadius, 0.45);
                        break;
                    case PartKind.Flipper:
                        CollideFlipper(m, floor, part, nowMs);
                        break;
                    case PartKind.Peg:
                        CollideCircleSolid(m, part.X, part.Y, TowerConstants.PegRadius, 0.72);
                        break;
                    case PartKind.Springboard:
                        CollideSpringboard(m, floor, part, nowMs);
                        break;
                    case PartKind.Conveyor:
                        CollideConveyor(m, part);
                        break;
                    case PartKind.Magnet:
                        CollideCircleSolid(m, part.X, part.Y, TowerConstants.MagnetBodyRadius, 0.3);
                        break;
                }
            }

            // Bell trigger (non-solid pass-through chime!).
            var bellDx = m.X - floor.BellX;
            var bellDy = m.Y - floor.BellY;
            var bellReach = TowerConstants.BellRadius + TowerConstants.MarbleRadius;
            if (bellDx * bellDx + bellDy * bellDy <= bellReach * bellReach)
            {
                if (m.HitBellFloors.Add(floor.Id))
                {
                    m.Score += 100;
                    m.BellsHit++;
                    floor.BellLitUntilMs = nowMs + TowerConstants.BellLitMs;
                    m.TouchBuilder(floor.OwnerLabel);
                    EmitHitLocked(floor.Index, floor.BellX, floor.BellY - 18, HitWord.Ding, HitSfx.Ding, floor.Index % 5);
                }
            }

            // Side walls.
            var minX = TowerConstants.WallThickness + TowerConstants.MarbleRadius;
            var maxX = TowerConstants.FloorWidth - TowerConstants.WallThickness - TowerConstants.MarbleRadius;
            if (m.X < minX)
            {
                m.X = minX;
                m.Vx = Math.Abs(m.Vx) * 0.62;
            }
            else if (m.X > maxX)
            {
                m.X = maxX;
                m.Vx = -Math.Abs(m.Vx) * 0.62;
            }

            // Ceiling.
            var minY = TowerConstants.WallThickness + TowerConstants.MarbleRadius;
            if (m.Y < minY && Math.Abs(m.X - floor.EntryX) > TowerConstants.ChuteWidth * 0.5)
            {
                m.Y = minY;
                m.Vy = Math.Abs(m.Vy) * 0.55;
            }

            // Floor vs Exit chute vs Bypass trapdoor.
            var floorTop = TowerConstants.FloorHeight - TowerConstants.WallThickness - TowerConstants.MarbleRadius;
            var overExit = Math.Abs(m.X - floor.ExitX) <= TowerConstants.ChuteWidth * 0.5;
            var bypassOpen = nowMs < floor.BypassUntilMs;

            if (!overExit && !bypassOpen && m.Y > floorTop)
            {
                m.Y = floorTop;
                if (Math.Abs(m.Vy) > 35)
                    m.Vy = -Math.Abs(m.Vy) * 0.42;
                else
                    m.Vy = 0;
                m.Vx *= 0.96;
            }

            // Floor transfer or finish goal!
            if (m.Y > TowerConstants.FloorHeight + TowerConstants.MarbleRadius)
            {
                if (m.FloorIndex + 1 < floors.Count)
                {
                    m.FloorIndex++;
                    var nextFloor = floors[m.FloorIndex];
                    m.X = nextFloor.EntryX;
                    m.Y = 18;
                    m.Vx *= 0.25;
                    m.Vy = Math.Clamp(m.Vy, 125, 420);
                    m.LastMovedAtMs = nowMs;
                    m.AnchorX = m.X;
                    m.AnchorY = m.Y;
                    m.TouchBuilder(nextFloor.OwnerLabel);
                }
                else
                {
                    CompleteRunLocked(m, nowMs);
                    marbles.RemoveAt(i);
                    continue;
                }
            }

            ClampMarbleSpeed(m);

            // Anti-jam check.
            var movedDistSq = (m.X - m.AnchorX) * (m.X - m.AnchorX) + (m.Y - m.AnchorY) * (m.Y - m.AnchorY);
            if (movedDistSq > TowerConstants.JamMoveRadius * TowerConstants.JamMoveRadius)
            {
                m.AnchorX = m.X;
                m.AnchorY = m.Y;
                m.LastMovedAtMs = nowMs;
            }
            else if (nowMs - m.LastMovedAtMs >= (long)(TowerConstants.JamSeconds * 1000))
            {
                floor.BypassUntilMs = nowMs + TowerConstants.BypassDurationMs;
                floor.JamStreak++;
                m.LastMovedAtMs = nowMs;
                m.Vy = Math.Max(m.Vy, 190);
                EmitHitLocked(floor.Index, m.X, Math.Max(42, m.Y - 22), HitWord.Jammed, HitSfx.Jam, 0);
                structuralRev++;
            }
        }
    }

    private void CompleteRunLocked(MutableMarble m, long nowMs)
    {
        var lastFloor = floors[^1];
        var totalScore = m.Score + 50 * floors.Count;
        var durationMs = Math.Max(100, nowMs - m.StartedAtMs);
        var credit = new RunCredit(totalScore, floors.Count, m.BellsHit, durationMs, m.TouchedBuilders.ToImmutableArray());
        lastRun = credit;
        runsCompleted++;
        if (bestRun is null || credit.Score > bestRun.Score || (credit.Score == bestRun.Score && credit.DurationMs < bestRun.DurationMs))
            bestRun = credit;

        EmitHitLocked(lastFloor.Index, lastFloor.ExitX, TowerConstants.FloorHeight - 46, HitWord.Goal, HitSfx.Goal, 4);
        nextRespawnAtMs = nowMs + TowerConstants.RespawnDelayMs;
        structuralRev++;
    }

    private void ApplyFanWind(MutableMarble m, MutableFloor floor, MutablePart fan, double dt, long nowMs)
    {
        var rad = fan.AngleDeg * Math.PI / 180.0;
        var dirX = Math.Cos(rad);
        var dirY = Math.Sin(rad);
        var relX = m.X - fan.X;
        var relY = m.Y - fan.Y;
        var along = relX * dirX + relY * dirY;
        var across = -relX * dirY + relY * dirX;

        if (along < 12 || along > TowerConstants.FanWindLength || Math.Abs(across) > TowerConstants.FanWindHalfWidth)
            return;

        var falloff = 1.0 - (along / TowerConstants.FanWindLength) * 0.45;
        var boost = nowMs < fan.ActiveUntilMs ? TowerConstants.FanBoostMultiplier : 1.0;
        var accel = TowerConstants.FanAccel * falloff * boost;
        m.Vx += dirX * accel * dt;
        m.Vy += dirY * accel * dt;

        var key = (floor.Id, fan.Id);
        if (!lastFanWhoosh.TryGetValue(key, out var prev) || nowMs - prev >= 900)
        {
            lastFanWhoosh[key] = nowMs;
            EmitHitLocked(floor.Index, fan.X + dirX * 36, fan.Y + dirY * 36 - 10, HitWord.Fwoosh, HitSfx.Whoosh, floor.Index % 5);
        }
    }

    private void CollideBumper(MutableMarble m, MutableFloor floor, MutablePart bumper, long nowMs)
    {
        var dx = m.X - bumper.X;
        var dy = m.Y - bumper.Y;
        var minDist = TowerConstants.BumperRadius + TowerConstants.MarbleRadius;
        var distSq = dx * dx + dy * dy;
        if (distSq >= minDist * minDist || distSq < 1e-8) return;

        var dist = Math.Sqrt(distSq);
        var nx = dx / dist;
        var ny = dy / dist;
        m.X = bumper.X + nx * (minDist + 0.5);
        m.Y = bumper.Y + ny * (minDist + 0.5);

        var tired = nowMs < bumper.TiredUntilMs;
        var vn = m.Vx * nx + m.Vy * ny;
        if (vn < 0)
        {
            var bounce = tired ? 0.2 : 1.12;
            m.Vx -= (1.0 + bounce) * vn * nx;
            m.Vy -= (1.0 + bounce) * vn * ny;
        }

        if (tired) return;

        var speed = Math.Sqrt(m.Vx * m.Vx + m.Vy * m.Vy);
        if (speed < 330)
        {
            m.Vx = nx * 330;
            m.Vy = ny * 330 - 30;
        }

        bumper.ActiveUntilMs = nowMs + TowerConstants.ActiveBumperMs;
        var key = (floor.Id, bumper.Id);
        if (!hitTimes.TryGetValue(key, out var list))
        {
            list = [];
            hitTimes[key] = list;
        }
        list.RemoveAll(t => nowMs - t > TowerConstants.FatigueWindowMs);
        list.Add(nowMs);

        if (list.Count >= TowerConstants.FatigueHits)
        {
            bumper.TiredUntilMs = nowMs + TowerConstants.TiredDurationMs;
            list.Clear();
            EmitHitLocked(floor.Index, bumper.X, bumper.Y - 26, HitWord.Tired, HitSfx.Tired, 0);
        }
        else
        {
            EmitHitLocked(floor.Index, bumper.X, bumper.Y - 26, HitWord.Boing, HitSfx.Boing, floor.Index % 5);
        }
    }

    /// <summary>A magnet pulls marbles toward its body, and more strongly the closer they are.</summary>
    private static void ApplyMagnetPull(MutableMarble m, MutablePart magnet, double dt, long nowMs)
    {
        var dx = magnet.X - m.X;
        var dy = magnet.Y - m.Y;
        var distSq = dx * dx + dy * dy;
        var reach = TowerConstants.MagnetReach;
        if (distSq > reach * reach || distSq < 1) return;

        var dist = Math.Sqrt(distSq);
        var strength = 1.0 - dist / reach;
        var accel = TowerConstants.MagnetAccel * strength;
        m.Vx += dx / dist * accel * dt;
        m.Vy += dy / dist * accel * dt;
        magnet.ActiveUntilMs = nowMs + TowerConstants.ActiveMagnetMs;
    }

    /// <summary>A springboard throws a marble away from its pad, which sends it up when the pad lies flat.</summary>
    private void CollideSpringboard(MutableMarble m, MutableFloor floor, MutablePart pad, long nowMs)
    {
        if (!CollideSegment(m, pad.X, pad.Y, pad.AngleDeg, pad.Length, TowerConstants.SpringHalfThickness, restitution: 0.6, tangentialDamp: 0.998, out var nx, out var ny))
            return;
        if (nowMs < pad.ActiveUntilMs - 60) return;

        pad.ActiveUntilMs = nowMs + TowerConstants.ActiveSpringMs;
        var along = m.Vx * nx + m.Vy * ny;
        var push = Math.Max(TowerConstants.SpringKick - along, 0);
        m.Vx += nx * push;
        m.Vy += ny * push;
        ClampMarbleSpeed(m);
        EmitHitLocked(floor.Index, pad.X, pad.Y - 22, HitWord.Boing, HitSfx.Boing, floor.Index % 5);
    }

    /// <summary>A conveyor carries a marble that touches it toward its angle, up to a top speed.</summary>
    private static void CollideConveyor(MutableMarble m, MutablePart belt)
    {
        if (!CollideSegment(m, belt.X, belt.Y, belt.AngleDeg, belt.Length, TowerConstants.ConveyorHalfThickness, restitution: 0.1, tangentialDamp: 1.0))
            return;

        var rad = belt.AngleDeg * Math.PI / 180.0;
        var tx = Math.Cos(rad);
        var ty = Math.Sin(rad);
        var along = m.Vx * tx + m.Vy * ty;
        if (along >= TowerConstants.ConveyorSpeed) return;

        var gain = Math.Min(TowerConstants.ConveyorAccel * TowerConstants.StepDt, TowerConstants.ConveyorSpeed - along);
        m.Vx += tx * gain;
        m.Vy += ty * gain;
    }

    private void CollideFlipper(MutableMarble m, MutableFloor floor, MutablePart flipper, long nowMs)
    {
        if (!CollideSegment(m, flipper.X, flipper.Y, flipper.AngleDeg, flipper.Length, TowerConstants.FlipperHalfThickness, restitution: 0.72, tangentialDamp: 0.995, out var nx, out var ny))
            return;

        if (nowMs >= flipper.ActiveUntilMs - 40)
        {
            flipper.ActiveUntilMs = nowMs + TowerConstants.ActiveFlipperMs;
            // Ensure upward-ish lively kick.
            var kickY = Math.Min(ny, -0.55);
            var kickX = nx;
            var len = Math.Sqrt(kickX * kickX + kickY * kickY);
            if (len > 1e-6)
            {
                kickX /= len;
                kickY /= len;
            }
            m.Vx += kickX * 260;
            m.Vy = Math.Min(m.Vy, -260) + kickY * 210;
            ClampMarbleSpeed(m);
            EmitHitLocked(floor.Index, flipper.X, flipper.Y - 20, HitWord.Kronk, HitSfx.Kronk, floor.Index % 5);
        }
    }

    private void ApplyFlipperKickToNearbyMarbles(MutableFloor floor, MutablePart flipper, long nowMs)
    {
        _ = nowMs;
        foreach (var m in marbles)
        {
            if (m.FloorIndex != floor.Index) continue;
            var dx = m.X - flipper.X;
            var dy = m.Y - flipper.Y;
            if (dx * dx + dy * dy <= 76 * 76)
            {
                var rad = flipper.AngleDeg * Math.PI / 180.0;
                var nx = Math.Sin(rad);
                var ny = -Math.Cos(rad);
                if (ny > 0) { nx = -nx; ny = -ny; }
                m.Vx += nx * 180;
                m.Vy = Math.Min(m.Vy - 340, -280);
                ClampMarbleSpeed(m);
            }
        }
    }

    private void NudgeOverlappingMarbles(int floorIndex, MutablePart part, double dx, double dy)
    {
        var impulseX = Math.Clamp(dx * 12, -TowerConstants.MaxDragImpulse, TowerConstants.MaxDragImpulse);
        var impulseY = Math.Clamp(dy * 12, -TowerConstants.MaxDragImpulse, TowerConstants.MaxDragImpulse);
        foreach (var m in marbles)
        {
            if (m.FloorIndex != floorIndex) continue;
            var px = m.X - part.X;
            var py = m.Y - part.Y;
            var reach = part.Kind is PartKind.Ramp or PartKind.Flipper or PartKind.Springboard or PartKind.Conveyor ? part.Length * 0.5 + 20 : 38;
            if (px * px + py * py <= reach * reach)
            {
                m.Vx += impulseX;
                m.Vy += impulseY;
                ClampMarbleSpeed(m);
            }
        }
    }

    private static void CollideCircleSolid(MutableMarble m, double cx, double cy, double radius, double restitution)
    {
        var dx = m.X - cx;
        var dy = m.Y - cy;
        var minDist = radius + TowerConstants.MarbleRadius;
        var distSq = dx * dx + dy * dy;
        if (distSq >= minDist * minDist || distSq < 1e-8) return;

        var dist = Math.Sqrt(distSq);
        var nx = dx / dist;
        var ny = dy / dist;
        m.X = cx + nx * (minDist + 0.4);
        m.Y = cy + ny * (minDist + 0.4);

        var vn = m.Vx * nx + m.Vy * ny;
        if (vn < 0)
        {
            m.Vx -= (1.0 + restitution) * vn * nx;
            m.Vy -= (1.0 + restitution) * vn * ny;
        }
    }

    private static bool CollideSegment(MutableMarble m, double cx, double cy, double angleDeg, double length, double halfThickness, double restitution, double tangentialDamp) =>
        CollideSegment(m, cx, cy, angleDeg, length, halfThickness, restitution, tangentialDamp, out _, out _);

    private static bool CollideSegment(MutableMarble m, double cx, double cy, double angleDeg, double length, double halfThickness, double restitution, double tangentialDamp, out double outNx, out double outNy)
    {
        var rad = angleDeg * Math.PI / 180.0;
        var tx = Math.Cos(rad);
        var ty = Math.Sin(rad);
        var half = length * 0.5;
        var ax = cx - tx * half;
        var ay = cy - ty * half;
        var bx = cx + tx * half;
        var by = cy + ty * half;

        var abx = bx - ax;
        var aby = by - ay;
        var abLenSq = abx * abx + aby * aby;
        var t = abLenSq < 1e-8 ? 0 : Math.Clamp(((m.X - ax) * abx + (m.Y - ay) * aby) / abLenSq, 0.0, 1.0);
        var qx = ax + abx * t;
        var qy = ay + aby * t;

        var dx = m.X - qx;
        var dy = m.Y - qy;
        var minDist = halfThickness + TowerConstants.MarbleRadius;
        var distSq = dx * dx + dy * dy;
        if (distSq >= minDist * minDist || distSq < 1e-8)
        {
            outNx = 0;
            outNy = -1;
            return false;
        }

        var dist = Math.Sqrt(distSq);
        var nx = dx / dist;
        var ny = dy / dist;
        outNx = nx;
        outNy = ny;

        m.X = qx + nx * (minDist + 0.35);
        m.Y = qy + ny * (minDist + 0.35);

        var vn = m.Vx * nx + m.Vy * ny;
        if (vn < 0)
        {
            m.Vx -= (1.0 + restitution) * vn * nx;
            m.Vy -= (1.0 + restitution) * vn * ny;
        }

        // Light tangential damping keeps rolling smooth without feeling sticky.
        var vt = m.Vx * tx + m.Vy * ty;
        var vnAfter = m.Vx * nx + m.Vy * ny;
        vt *= tangentialDamp;
        m.Vx = vt * tx + vnAfter * nx;
        m.Vy = vt * ty + vnAfter * ny;
        return true;
    }

    private static void ClampMarbleSpeed(MutableMarble m)
    {
        var speedSq = m.Vx * m.Vx + m.Vy * m.Vy;
        var maxSq = TowerConstants.MaxSpeed * TowerConstants.MaxSpeed;
        if (speedSq > maxSq)
        {
            var scale = TowerConstants.MaxSpeed / Math.Sqrt(speedSq);
            m.Vx *= scale;
            m.Vy *= scale;
        }
    }

    private void EmitHitLocked(int floorIndex, double x, double y, string word, string sfx, int pitchStep)
    {
        recentHits.Add(new HitEvent(nextHitSeq++, floorIndex, x, y, word, sfx, pitchStep));
        if (recentHits.Count > 16)
            recentHits.RemoveRange(0, recentHits.Count - 16);
    }

    private TowerSnapshot SnapshotLocked() =>
        new(
            structuralRev,
            frameRev,
            simMs,
            visitors,
            runsCompleted,
            lastRun,
            bestRun,
            floors.Select(f => f.Freeze()).ToImmutableArray(),
            marbles.Select(m => m.Freeze()).ToImmutableArray(),
            recentHits.ToImmutableArray(),
            liveDrags.Values.ToImmutableArray());
}
