using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using DropHouse;

namespace Site.Pages;

public readonly record struct MarbleDto(int Id, int FloorIndex, double X, double Y, double Vx, double Vy, double Spin, int Style);

public readonly record struct PartStateDto(int FloorId, int PartId, int Flags, double X, double Y, double Angle);

public readonly record struct FloorStateDto(int FloorId, bool Lit, bool Bypass);

public readonly record struct HitDto(long Seq, int FloorIndex, double X, double Y, string Word, string Sfx, int Pitch);

/// <summary>Browser-local live physics frame pushed via Patch.Signals to the drop-house Datastar plugins.</summary>
[SignalName("_dhFrame")]
public sealed class DropHouseFrame : ClientSignals
{
    public long Rev { get; set; }
    public MarbleDto[] Marbles { get; set; } = [];
    public PartStateDto[] Parts { get; set; } = [];
    public FloorStateDto[] Floors { get; set; } = [];
    public HitDto[] Hits { get; set; } = [];

    private sealed record CachedEntry(long Rev, DropHouseFrame Frame);

    private sealed class FrameCache
    {
        public volatile CachedEntry? Latest;
    }

    private static readonly ConditionalWeakTable<DropHouseWorld, FrameCache> Caches = new();

    private static double R1(double value) => Math.Round(value, 1);

    private static bool IsDragged(ImmutableArray<LiveDragOverride> drags, int floorId, int partId)
    {
        foreach (var d in drags)
        {
            if (d.FloorId == floorId && d.PartId == partId)
                return true;
        }
        return false;
    }

    /// <summary>Returns the cached frame for the world's current revision so concurrent streams share one mapping.</summary>
    public static DropHouseFrame From(DropHouseWorld world, TowerSnapshot snap)
    {
        var cache = Caches.GetOrCreateValue(world);
        var latest = cache.Latest;
        if (latest is not null && latest.Rev == snap.FrameRev)
            return latest.Frame;

        var frame = From(snap);
        var current = cache.Latest;
        if (current is null || snap.FrameRev >= current.Rev)
            cache.Latest = new CachedEntry(snap.FrameRev, frame);
        return frame;
    }

    public static DropHouseFrame From(TowerSnapshot snap)
    {
        var drags = snap.LiveDragOverrides;
        var hasDrags = !drags.IsEmpty;
        var nowMs = snap.NowMs;

        var marbles = snap.Marbles.Length == 0 ? [] : new MarbleDto[snap.Marbles.Length];
        for (var i = 0; i < snap.Marbles.Length; i++)
        {
            var m = snap.Marbles[i];
            marbles[i] = new(m.Id, m.FloorIndex, R1(m.X), R1(m.Y), R1(m.Vx), R1(m.Vy), R1(m.SpinDeg), m.StyleIndex);
        }

        var partCount = 0;
        var floors = snap.Floors.Length == 0 ? [] : new FloorStateDto[snap.Floors.Length];
        for (var i = 0; i < snap.Floors.Length; i++)
        {
            var f = snap.Floors[i];
            floors[i] = new(f.Id, nowMs < f.BellLitUntilMs, nowMs < f.BypassUntilMs);
            foreach (var p in f.Parts)
            {
                if (nowMs < p.ActiveUntilMs || nowMs < p.TiredUntilMs || (hasDrags && IsDragged(drags, f.Id, p.Id)))
                    partCount++;
            }
        }

        PartStateDto[] parts;
        if (partCount == 0)
        {
            parts = [];
        }
        else
        {
            parts = new PartStateDto[partCount];
            var pi = 0;
            foreach (var f in snap.Floors)
            {
                foreach (var p in f.Parts)
                {
                    var flags = 0;
                    if (nowMs < p.ActiveUntilMs) flags |= 1;
                    if (nowMs < p.TiredUntilMs) flags |= 2;
                    if (hasDrags && IsDragged(drags, f.Id, p.Id)) flags |= 4;
                    if (flags != 0)
                        parts[pi++] = new(f.Id, p.Id, flags, R1(p.X), R1(p.Y), R1(p.AngleDeg));
                }
            }
        }

        var startHit = Math.Max(0, snap.RecentHits.Length - 6);
        var hitCount = snap.RecentHits.Length - startHit;
        var hits = hitCount == 0 ? [] : new HitDto[hitCount];
        for (var i = 0; i < hitCount; i++)
        {
            var h = snap.RecentHits[startHit + i];
            hits[i] = new(h.Seq, h.FloorIndex, R1(h.X), R1(h.Y), h.Word, h.Sfx, h.PitchStep);
        }

        return new DropHouseFrame
        {
            Rev = snap.FrameRev,
            Marbles = marbles,
            Parts = parts,
            Floors = floors,
            Hits = hits,
        };
    }
}

/// <summary>Pointer drag/rotate payload sent from the svg-drag plugin to the typed MovePart route.</summary>
[SignalName("dhDrag")]
public sealed class DropHouseDrag : ClientSignals
{
    public int FloorId { get; set; }
    public int PartId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public bool Commit { get; set; }
}

/// <summary>Datastar ES module plugins loaded from <c>wwwroot/</c>.</summary>
public static partial class DropHousePlugins
{
    [DatastarAttribute("sfx")]
    public static partial Widget Sfx(this Widget child, DropHouseFrame source, string mutedSignal);

    [DatastarAttribute("svg-interp")]
    public static partial Widget SvgInterp(
        this Widget child,
        DropHouseFrame source,
        string followSignal,
        string containerSelector,
        string indexAttr,
        string slotSelector,
        double roomHeight);

    [DatastarAttribute("svg-drag")]
    public static partial Widget SvgDrag(
        this Widget child,
        DropHouseDrag drag,
        string targetSelector,
        string rotateHandleSelector,
        string selectEvent,
        string moveEvent,
        double minX = 30,
        double maxX = 360,
        double minY = 30,
        double maxY = 250,
        int throttleMs = 90);

    [DatastarAttribute("drop-house-fx")]
    public static partial Widget DropHouseFx(this Widget child, DropHouseFrame source);
}
