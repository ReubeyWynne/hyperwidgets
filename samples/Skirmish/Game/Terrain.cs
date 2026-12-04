namespace Skirmish.Game;

public enum Ground { Water, Sand, Grass, Forest, Hills }

/// <summary>A procedurally generated kingdom: value noise in two octaves, thresholded into ground kinds.</summary>
public sealed class Terrain(int size, Ground[,] tiles, double[,] heights)
{
    public int Size { get; } = size;

    public Ground this[int x, int y] => tiles[x, y];

    /// <summary>The ground's height before it was thresholded into kinds. The map uses it for shading and water depth.</summary>
    public double Height(int x, int y) => heights[Math.Clamp(x, 0, Size - 1), Math.Clamp(y, 0, Size - 1)];

    public bool IsLand(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size && tiles[x, y] is not Ground.Water;

    public static Terrain Generate(int size, int seed)
    {
        var random = new Random(seed);
        double[,] Grid(int cells)
        {
            var g = new double[cells + 2, cells + 2];
            for (var i = 0; i < cells + 2; i++)
                for (var j = 0; j < cells + 2; j++)
                    g[i, j] = random.NextDouble();
            return g;
        }
        static double Smooth(double t) => t * t * (3 - 2 * t);
        double Sample(double[,] g, int cells, int x, int y)
        {
            double fx = (double)x / size * cells, fy = (double)y / size * cells;
            int ix = (int)fx, iy = (int)fy;
            double tx = Smooth(fx - ix), ty = Smooth(fy - iy);
            var top = g[ix, iy] + (g[ix + 1, iy] - g[ix, iy]) * tx;
            var bottom = g[ix, iy + 1] + (g[ix + 1, iy + 1] - g[ix, iy + 1]) * tx;
            return top + (bottom - top) * ty;
        }

        var coarse = Grid(5);
        var fine = Grid(12);
        var tiles = new Ground[size, size];
        var heights = new double[size, size];
        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                // Lower ground towards the edges, so the kingdom reads as an island.
                double dx = x / (size - 1.0) - 0.5, dy = y / (size - 1.0) - 0.5;
                var edge = Math.Sqrt(dx * dx + dy * dy) * 0.9;
                var h = heights[x, y] = 0.7 * Sample(coarse, 5, x, y) + 0.3 * Sample(fine, 12, x, y) - edge + 0.25;
                tiles[x, y] = h switch
                {
                    < 0.28 => Ground.Water,
                    < 0.33 => Ground.Sand,
                    < 0.52 => Ground.Grass,
                    < 0.62 => Ground.Forest,
                    _ => Ground.Hills,
                };
            }
        }
        return new Terrain(size, tiles, heights);
    }
}

/// <summary>
/// The isometric projection. Tile (x, y) is a diamond whose top corner is at ((x − y) × W/2 + origin, (x + y) × H/2 + top).
/// </summary>
public static class Iso
{
    public const double TileWidth = 48, TileHeight = 24, Top = 48;
    public static double Width => World.Size * TileWidth;
    public static double Height => World.Size * TileHeight + Top + 24;

    public static (double X, double Y) Corner(double x, double y) =>
        ((x - y) * TileWidth / 2 + Width / 2, (x + y) * TileHeight / 2 + Top);

    /// <summary>The centre of a town's 2 × 2 footprint.</summary>
    public static (double X, double Y) TownCentre(int x, int y) => Corner(x + 1, y + 1);
}
