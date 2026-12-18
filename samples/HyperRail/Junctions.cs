using static HyperRail.Station;

namespace HyperRail;

public enum Junction { Castlefield, PiccadillyEast, VictoriaEast, Salford }

public static class Junctions
{
    public static Junction? Between(Station end, Station approach) => (end, approach) switch
    {
        (Deansgate, Trafford or Crescent or Victoria) => Junction.Castlefield,
        (Piccadilly, Stockport or Airport or Sheffield or Stalybridge) => Junction.PiccadillyEast,
        (Victoria, Rochdale or Stalybridge) => Junction.VictoriaEast,
        (Crescent, Bolton or Wigan) => Junction.Salford,
        _ => null
    };
}
