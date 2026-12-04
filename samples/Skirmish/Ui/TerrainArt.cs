using System.Globalization;
using System.Text;
using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// Draws the kingdom's ground as one SVG file. The ground never changes, so the server builds the file once and the
/// browser caches it, and pages carry only a reference to it. The drawing shades each tile from the slope of the
/// height field, deepens the water away from the coast, rings the coasts with surf, and stands trees and mountains
/// on their tiles from back to front.
/// </summary>
public static class TerrainArt
{
    /// <summary>The board's thickness under its two front edges.</summary>
    private const double Slab = 16;

    public static string Svg(Terrain t)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns='http://www.w3.org/2000/svg' width='{N(Iso.Width)}' height='{N(Iso.Height)}' viewBox='0 0 {N(Iso.Width)} {N(Iso.Height)}'>");
        Board(sb, t);
        Ground(sb, t);
        Features(sb, t);
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static void Board(StringBuilder sb, Terrain t)
    {
        var (lx, ly) = Iso.Corner(0, t.Size);
        var (bx, by) = Iso.Corner(t.Size, t.Size);
        var (rx, ry) = Iso.Corner(t.Size, 0);
        var (tx, ty) = Iso.Corner(0, 0);
        // A soft shadow under the board, then its two visible sides in earth and rock.
        sb.Append($"<path d='M{N(tx)} {N(ty + 10)}L{N(rx + 6)} {N(ry + Slab + 6)}L{N(bx)} {N(by + Slab + 14)}L{N(lx - 6)} {N(ly + Slab + 6)}Z' fill='black' opacity='.35' style='filter:blur(8px)'/>");
        sb.Append($"<path d='M{N(lx)} {N(ly)}L{N(bx)} {N(by)}L{N(bx)} {N(by + Slab)}L{N(lx)} {N(ly + Slab)}Z' fill='#5a4330'/>");
        sb.Append($"<path d='M{N(bx)} {N(by)}L{N(rx)} {N(ry)}L{N(rx)} {N(ry + Slab)}L{N(bx)} {N(by + Slab)}Z' fill='#3e2e21'/>");
        // Strata lines along the sides.
        sb.Append($"<path d='M{N(lx)} {N(ly + 6)}L{N(bx)} {N(by + 6)}L{N(rx)} {N(ry + 6)}' fill='none' stroke='#2b2017' stroke-opacity='.5'/>");
    }

    // Base colours, which shading lightens or darkens.
    private static (int R, int G, int B) Base(Ground g) => g switch
    {
        Game.Ground.Sand => (0xc9, 0xb0, 0x78),
        Game.Ground.Grass => (0x6b, 0x8f, 0x45),
        Game.Ground.Forest => (0x4a, 0x70, 0x38),
        Game.Ground.Hills => (0x8f, 0x82, 0x68),
        _ => (0x2a, 0x63, 0x86),
    };

    /// <summary>A tile's shade, from −3 (in shadow) to 3 (facing the light), or water depth from 0 to −4.</summary>
    private static int Shade(Terrain t, int x, int y)
    {
        var h = t.Height(x, y);
        if (t[x, y] is Game.Ground.Water)
            return -(int)Math.Clamp((0.28 - h) / 0.035, 0, 4);
        // The light comes from the top left of the screen, which is the −x and −y side of a tile.
        var slope = (h - t.Height(x - 1, y)) + (h - t.Height(x, y - 1));
        var lift = (h - 0.45) * 2;
        return (int)Math.Round(Math.Clamp(slope * 60 + lift, -3, 3));
    }

    private static string Colour(Ground g, int shade)
    {
        var (r, gr, b) = Base(g);
        var f = g is Game.Ground.Water ? 1 + shade * 0.09 : 1 + shade * 0.045;
        int C(int v) => (int)Math.Clamp(Math.Round(v * f), 0, 255);
        return $"#{C(r):x2}{C(gr):x2}{C(b):x2}";
    }

    private static void Ground(StringBuilder sb, Terrain t)
    {
        // Each run of equal ground and shade along a row of tiles is one parallelogram, and each colour is one path.
        var paths = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal);
        var land = new StringBuilder();
        for (var y = 0; y < t.Size; y++)
        {
            var x = 0;
            while (x < t.Size)
            {
                var kind = t[x, y];
                var shade = Shade(t, x, y);
                var end = x;
                while (end + 1 < t.Size && t[end + 1, y] == kind && Shade(t, end + 1, y) == shade) end++;
                var quad = Quad(x, y, end + 1, y + 1);
                var colour = Colour(kind, shade);
                (paths.TryGetValue(colour, out var p) ? p : paths[colour] = new StringBuilder()).Append(quad);
                if (kind is not Game.Ground.Water) land.Append(quad);
                x = end + 1;
            }
        }
        // Water first, then surf around the land, then the land over the surf's inner half.
        foreach (var (colour, d) in paths.Where(p => IsWater(p.Key)))
            sb.Append($"<path d='{d}' fill='{colour}' stroke='{colour}' stroke-width='.6'/>");
        sb.Append($"<path d='{land}' fill='none' stroke='#cfe3e6' stroke-opacity='.18' stroke-width='14' stroke-linejoin='round'/>");
        sb.Append($"<path d='{land}' fill='none' stroke='#e6f1ee' stroke-opacity='.45' stroke-width='5' stroke-linejoin='round'/>");
        foreach (var (colour, d) in paths.Where(p => !IsWater(p.Key)))
            sb.Append($"<path d='{d}' fill='{colour}' stroke='{colour}' stroke-width='.6'/>");
    }

    private static readonly HashSet<string> WaterColours = [.. Enumerable.Range(-4, 5).Select(s => Colour(Game.Ground.Water, s))];

    private static bool IsWater(string colour) => WaterColours.Contains(colour);

    private static string Quad(double x0, double y0, double x1, double y1)
    {
        var a = Iso.Corner(x0, y0); var b = Iso.Corner(x1, y0); var c = Iso.Corner(x1, y1); var d = Iso.Corner(x0, y1);
        return $"M{N(a.X)} {N(a.Y)}L{N(b.X)} {N(b.Y)}L{N(c.X)} {N(c.Y)}L{N(d.X)} {N(d.Y)}Z";
    }

    private static void Features(StringBuilder sb, Terrain t)
    {
        // Trees and mountains stand on their tiles, so they are drawn from the back row to the front.
        for (var depth = 0; depth < 2 * t.Size - 1; depth++)
        {
            for (var x = Math.Max(0, depth - t.Size + 1); x <= Math.Min(depth, t.Size - 1); x++)
            {
                var y = depth - x;
                var (cx, cy) = Iso.Corner(x + 0.5, y + 0.5);
                switch (t[x, y])
                {
                    case Game.Ground.Forest:
                        Tree(sb, cx - 9 + Jitter(x, y, 1) * 4, cy - 2 + Jitter(x, y, 2) * 3, 1);
                        Tree(sb, cx + 6 + Jitter(x, y, 3) * 4, cy - 5 + Jitter(x, y, 4) * 3, 0.85);
                        Tree(sb, cx + Jitter(x, y, 5) * 4, cy + 4 + Jitter(x, y, 6) * 2, 1.1);
                        break;
                    case Game.Ground.Grass when Jitter(x, y, 7) > 0.8:
                        Tree(sb, cx + Jitter(x, y, 8) * 8, cy + Jitter(x, y, 9) * 4, 0.9);
                        break;
                    case Game.Ground.Hills when Jitter(x, y, 10) > 0.6 || t.Height(x, y) > 0.82 && Jitter(x, y, 10) > 0.2:
                        Mountain(sb, cx + Jitter(x, y, 11) * 5, cy + 4, 1 + (t.Height(x, y) - 0.62) * 3, t.Height(x, y) > 0.86);
                        break;
                    case Game.Ground.Hills when Jitter(x, y, 12) > 0.2:
                        Tree(sb, cx + Jitter(x, y, 13) * 8, cy + Jitter(x, y, 14) * 4, 0.8);
                        break;
                }
            }
        }
    }

    private static void Tree(StringBuilder sb, double x, double y, double s)
    {
        double w = 6 * s, h = 17 * s;
        sb.Append($"<ellipse cx='{N(x + 2)}' cy='{N(y)}' rx='{N(w + 1)}' ry='{N(w * 0.45)}' fill='#1b2a12' opacity='.35'/>");
        sb.Append($"<path d='M{N(x - w)} {N(y)}L{N(x)} {N(y - h)}L{N(x + w)} {N(y)}Q{N(x)} {N(y + 2.5 * s)} {N(x - w)} {N(y)}Z' fill='#2f5a2a'/>");
        sb.Append($"<path d='M{N(x)} {N(y - h)}L{N(x + w)} {N(y)}Q{N(x + w / 2)} {N(y + 1.8 * s)} {N(x)} {N(y + 1.2 * s)}Z' fill='#1f4120'/>");
        sb.Append($"<path d='M{N(x - w * 0.55)} {N(y - h * 0.35)}L{N(x)} {N(y - h * 0.75)}' stroke='#5f8f46' stroke-width='{N(1.2 * s)}' stroke-linecap='round'/>");
    }

    private static void Mountain(StringBuilder sb, double x, double y, double s, bool snow)
    {
        double w = 20 * s, h = 22 * s;
        sb.Append($"<path d='M{N(x - w)} {N(y)}L{N(x - w * 0.15)} {N(y - h)}L{N(x + w * 0.1)} {N(y - h * 0.78)}L{N(x + w)} {N(y)}Z' fill='#9c8e72'/>");
        sb.Append($"<path d='M{N(x - w * 0.15)} {N(y - h)}L{N(x + w * 0.1)} {N(y - h * 0.78)}L{N(x + w)} {N(y)}L{N(x + w * 0.05)} {N(y)}L{N(x - w * 0.05)} {N(y - h * 0.4)}Z' fill='#6b5f4b'/>");
        if (snow)
            sb.Append($"<path d='M{N(x - w * 0.36)} {N(y - h * 0.68)}L{N(x - w * 0.15)} {N(y - h)}L{N(x + w * 0.1)} {N(y - h * 0.78)}L{N(x + w * 0.2)} {N(y - h * 0.62)}L{N(x)} {N(y - h * 0.7)}L{N(x - w * 0.18)} {N(y - h * 0.6)}Z' fill='#f1ece0'/>");
    }

    /// <summary>A repeatable value from −1 to 1 for a tile, so the drawing is the same on every start.</summary>
    private static double Jitter(int x, int y, int salt)
    {
        var h = (uint)(x * 374761393 + y * 668265263 + salt * 2246822519u);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return h / (double)uint.MaxValue * 2 - 1;
    }

    private static string N(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);
}
