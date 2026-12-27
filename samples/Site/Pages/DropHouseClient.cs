using DropHouse;

namespace Site.Pages;

public sealed record MarbleDto(int Id, int FloorIndex, double X, double Y, double Vx, double Vy, double Spin, int Style);

public sealed record PartStateDto(int FloorId, int PartId, int Flags, double X, double Y, double Angle);

public sealed record FloorStateDto(int FloorId, bool Lit, bool Bypass);

public sealed record HitDto(long Seq, int FloorIndex, double X, double Y, string Word, string Sfx, int Pitch);

/// <summary>Browser-local live physics frame pushed via Patch.Signals to the drop-house Datastar module.</summary>
[SignalName("_dhFrame")]
public sealed class DropHouseFrame : ClientSignals
{
    public long Rev { get; set; }
    public List<MarbleDto> Marbles { get; set; } = [];
    public List<PartStateDto> Parts { get; set; } = [];
    public List<FloorStateDto> Floors { get; set; } = [];
    public List<HitDto> Hits { get; set; } = [];

    private static double R1(double value) => Math.Round(value, 1);

    public static DropHouseFrame From(TowerSnapshot snap)
    {
        var dragSet = new HashSet<(int, int)>();
        foreach (var d in snap.LiveDragOverrides)
            dragSet.Add((d.FloorId, d.PartId));

        var marbles = new List<MarbleDto>(snap.Marbles.Length);
        foreach (var m in snap.Marbles)
            marbles.Add(new(m.Id, m.FloorIndex, R1(m.X), R1(m.Y), R1(m.Vx), R1(m.Vy), R1(m.SpinDeg), m.StyleIndex));

        var parts = new List<PartStateDto>();
        foreach (var f in snap.Floors)
        {
            foreach (var p in f.Parts)
            {
                var flags = 0;
                if (snap.NowMs < p.ActiveUntilMs) flags |= 1;
                if (snap.NowMs < p.TiredUntilMs) flags |= 2;
                if (dragSet.Contains((f.Id, p.Id))) flags |= 4;
                if (flags != 0)
                    parts.Add(new(f.Id, p.Id, flags, R1(p.X), R1(p.Y), R1(p.AngleDeg)));
            }
        }

        var floors = new List<FloorStateDto>(snap.Floors.Length);
        foreach (var f in snap.Floors)
            floors.Add(new(f.Id, snap.NowMs < f.BellLitUntilMs, snap.NowMs < f.BypassUntilMs));

        var startHit = Math.Max(0, snap.RecentHits.Length - 6);
        var hits = new List<HitDto>(snap.RecentHits.Length - startHit);
        for (var i = startHit; i < snap.RecentHits.Length; i++)
        {
            var h = snap.RecentHits[i];
            hits.Add(new(h.Seq, h.FloorIndex, R1(h.X), R1(h.Y), h.Word, h.Sfx, h.PitchStep));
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

/// <summary>Pointer drag/rotate payload sent from the drop-house module to the typed MovePart route.</summary>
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

/// <summary>Datastar ES module plugin loaded from <c>wwwroot/drophouse.js</c>.</summary>
public static partial class DropHousePlugins
{
    [DatastarAttribute("drop-house")]
    public static partial Widget DropHousePlugin(this Widget child, DropHouseFrame frame, DropHouseDrag drag);
}
