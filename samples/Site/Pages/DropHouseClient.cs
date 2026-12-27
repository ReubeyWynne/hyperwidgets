using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using DropHouse;

namespace Site.Pages;

public readonly record struct MarbleDto(int Id, int FloorIndex, double X, double Y, double Vx, double Vy, double Spin, int Style);

public readonly record struct PartStateDto(int FloorId, int PartId, int Flags, double X, double Y, double Angle);

public readonly record struct HitDto(long Seq, int FloorIndex, double X, double Y, string Word, string Sfx, int Pitch);

/// <summary>Browser-local live physics frame pushed via Patch.Signals to the drop-house Datastar plugins.</summary>
[SignalName("_dhFrame")]
public sealed class DropHouseFrame : ClientSignals
{
    public long Rev { get; set; }
    public MarbleDto[] Marbles { get; set; } = [];
    public PartStateDto[] Parts { get; set; } = [];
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
        
        var marbles = snap.Marbles.Length == 0 ? [] : new MarbleDto[snap.Marbles.Length];
        for (var i = 0; i < snap.Marbles.Length; i++)
        {
            var m = snap.Marbles[i];
            marbles[i] = new(m.Id, m.FloorIndex, R1(m.X), R1(m.Y), R1(m.Vx), R1(m.Vy), R1(m.SpinDeg), m.StyleIndex);
        }

        // Only parts that another player is dragging are in the frame. Their state flags travel as signals.
        List<PartStateDto> dragged = [];
        if (hasDrags)
        {
            foreach (var f in snap.Floors)
                foreach (var p in f.Parts)
                    if (IsDragged(drags, f.Id, p.Id))
                        dragged.Add(new(f.Id, p.Id, 4, R1(p.X), R1(p.Y), R1(p.AngleDeg)));
        }
        var parts = dragged.ToArray();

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

/// <summary>
/// The live state of each part and floor as small signals, such as <c>_dhState.p4x12</c>. A shape reads its own
/// signal with <c>ClassWhen</c>, so no rule has to read the class of an ancestor.
/// </summary>
public static class DropHouseState
{
    public const string Group = "_dhState";

    /// <summary>Bit 1: the part just moved. Bit 2: the part is tired.</summary>
    public const int Active = 1;
    public const int Tired = 2;

    /// <summary>Bit 1: the bell is lit. Bit 2: the floor lets the marble through.</summary>
    public const int Lit = 1;
    public const int Bypass = 2;

    public static Signal<int> Part(int floorId, int partId) => new($"{Group}.p{floorId}x{partId}");

    public static Signal<int> Floor(int floorId) => new($"{Group}.f{floorId}");

    private static Dictionary<string, int> Read(TowerSnapshot snap)
    {
        var now = snap.NowMs;
        var flags = new Dictionary<string, int>();
        foreach (var floor in snap.Floors)
        {
            var f = (now < floor.BellLitUntilMs ? Lit : 0) | (now < floor.BypassUntilMs ? Bypass : 0);
            if (f != 0) flags[$"f{floor.Id}"] = f;
            foreach (var part in floor.Parts)
            {
                var p = (now < part.ActiveUntilMs ? Active : 0) | (now < part.TiredUntilMs ? Tired : 0);
                if (p != 0) flags[$"p{floor.Id}x{part.Id}"] = p;
            }
        }
        return flags;
    }

    /// <summary>The signals that changed between two snapshots. A state that ended is sent as 0.</summary>
    public static Patch Changes(TowerSnapshot? previous, TowerSnapshot next)
    {
        var before = previous is null ? [] : Read(previous);
        var after = Read(next);
        Dictionary<string, int> changed = [];
        foreach (var (key, value) in after)
            if (!before.TryGetValue(key, out var old) || old != value)
                changed[key] = value;
        foreach (var key in before.Keys)
            if (!after.ContainsKey(key)) changed[key] = 0;
        return changed.Count == 0 ? Patch.None : Patch.Signals(Group, changed);
    }
}
