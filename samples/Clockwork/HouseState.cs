namespace Clockwork;

public enum RoomId
{
    Attic,
    Radio,
    Greenhouse,
    Basement,
}

public enum RoomMood
{
    Warm,
    Alt,
    Off,
}

public enum SkyTarget
{
    Moon,
    Saturn,
    Comet,
}

public sealed record Capsule(int Id, double Progress);

public sealed record StarNote(int Index, string Text);

public sealed record Firefly(string Id, double X, double Y, int Hue);

public sealed record AudioCue(long Seq, string Tokens, string Caption);

public sealed record HouseSnapshot(
    long Revision,
    bool Blackout,
    RoomMood AtticMood,
    RoomMood RadioMood,
    RoomMood GreenhouseMood,
    RoomMood BasementMood,
    bool DomeOpen,
    SkyTarget Telescope,
    bool DeckPlaying,
    int DeckStep,
    bool[] Pattern,
    int VuLevel,
    bool RainOn,
    bool CatAwake,
    string CatLine,
    int BoilerPressure,
    int ValveAngle,
    bool SteamBurst,
    int Blowoffs,
    Capsule[] Capsules,
    int DeliveredCount,
    StarNote[] Stars,
    Firefly[] Fireflies,
    AudioCue LastCue,
    double TubeSpeed = 1.0,
    int FogLevel = 0,
    int HeatLevel = 0,
    int Puddle = 0,
    bool Dripping = false,
    int ScopedStar = -1)
{
    public RoomMood MoodOf(RoomId room) => room switch
    {
        RoomId.Attic => AtticMood,
        RoomId.Radio => RadioMood,
        RoomId.Greenhouse => GreenhouseMood,
        RoomId.Basement => BasementMood,
        _ => RoomMood.Warm,
    };

    public bool StepActive(int voice, int step) => Pattern[voice * ClockworkWorld.StepCount + step];
}
