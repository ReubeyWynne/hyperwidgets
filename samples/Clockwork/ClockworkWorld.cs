namespace Clockwork;

/// <summary>Thread-safe, TimeProvider-driven simulation for No. 7 Clockwork House.</summary>
public sealed class ClockworkWorld
{
    public const int VoiceCount = 3;
    public const int StepCount = 8;
    public const int MaxCapsules = 3;
    public const int StarCount = 5;
    public const int MaxFireflies = 16;
    public const int MaxStarNoteLength = 48;
    public const int MinPressure = 18;
    public const int MaxPressure = 100;
    public const int ReliefResetPressure = 20;
    public const int PressurePerCrank = 22;
    public const double VentRatePsiPerSecond = 4.0;
    public const double StepDurationSeconds = 0.35;
    public const double CapsuleTravelSeconds = 6.4;
    public const double SteamBurstSeconds = 1.8;
    public const double CatAwakeSeconds = 4.5;
    public const double FireflyIdleSeconds = 45.0;

    // Cross-room chains.
    /// <summary>Capsules travel up to this many times faster when the boiler is at full pressure.</summary>
    public const double MaxTubeSpeed = 2.0;
    /// <summary>Tube progress at which a capsule passes the conservatory ceiling above the window cat.</summary>
    public const double CatPassProgress = 0.117;
    public const double LeakSecondsPerPuddle = 4.0;
    public const int MaxPuddle = 3;
    public const double DripSeconds = 3.0;
    public const int FogStartPressure = 55;
    public const int HeatStartPressure = 45;

    // Shared logical coordinates (1440 x 900) for both firefly presence and scene layout.
    public const double AtticLampX = 760, AtticLampY = 175;
    public const double DomeX = 460, DomeY = 165;
    public const double TelescopeX = 465, TelescopeY = 235;
    public const double SendPlungerX = 1045, SendPlungerY = 248;
    public const double RadioLampX = 490, RadioLampY = 355;
    public const double DeckX = 490, DeckY = 475;
    public const double GreenhouseLampX = 955, GreenhouseLampY = 355;
    public const double RainLeverX = 825, RainLeverY = 430;
    public const double CatX = 1045, CatY = 492;
    public const double BasementLampX = 720, BasementLampY = 615;
    public const double BreakerX = 365, BreakerY = 695;
    public const double BoilerWheelX = 685, BoilerWheelY = 708;
    public const double CatchBasketX = 1055, CatchBasketY = 735;

    public static readonly (double X, double Y)[] StarPositions =
    [
        (160, 210),
        (235, 86),
        (690, 56),
        (1190, 78),
        (1290, 218),
    ];

    private static readonly string[] CatLines = ["prrr...", "mrrp!", "*tail flick*", "*blink*"];
    private static readonly string[] VoiceLabels = ["Chime", "Tick", "Hum"];

    private sealed class VisitorEntry
    {
        public required double X { get; set; }
        public required double Y { get; set; }
        public required int Hue { get; set; }
        public required long LastSeenTick { get; set; }
    }

    private readonly TimeProvider time;
    private readonly Lock gate = new();

    private long revision = 1;
    private long cueSeq = 1;
    private AudioCue lastCue = new(1, "", "House quiet. Pull a cord or crank the boiler.");
    private long lastTick;

    private bool blackout;
    private RoomMood atticMood = RoomMood.Warm;
    private RoomMood radioMood = RoomMood.Warm;
    private RoomMood greenhouseMood = RoomMood.Warm;
    private RoomMood basementMood = RoomMood.Warm;

    private bool domeOpen;
    private SkyTarget telescope = SkyTarget.Moon;

    private bool deckPlaying = true;
    private int deckStep;
    private double stepAccumulator;
    private readonly bool[] pattern = BuildDefaultPattern();

    private bool rainOn;
    private bool catAwake;
    private int catLineIndex;
    private string catLine = CatLines[0];
    private double catRemainingSeconds;

    private double leakSeconds;
    private double dripRemainingSeconds;

    private double pressure = 36;
    private int valveAngle;
    private bool steamBurst;
    private double steamRemainingSeconds;
    private int blowoffs;

    private int nextCapsuleId = 1;
    private readonly List<(int Id, double Progress)> capsules = [];
    private int deliveredCount;

    private readonly StarNote[] stars =
    [
        new(0, "Orion's belt is tight tonight"),
        new(1, ""),
        new(2, ""),
        new(3, "Watch the boiler at 100 PSI"),
        new(4, ""),
    ];

    private readonly Dictionary<string, VisitorEntry> visitors = new(StringComparer.Ordinal);
    private HouseSnapshot? cached;

    public ClockworkWorld(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        this.time = time;
        lastTick = time.GetTimestamp();
    }

    private static bool[] BuildDefaultPattern()
    {
        var grid = new bool[VoiceCount * StepCount];
        // Brass chime: steps 0, 3, 6
        grid[0 * StepCount + 0] = true;
        grid[0 * StepCount + 3] = true;
        grid[0 * StepCount + 6] = true;
        // Woodblock tick: steps 2, 4, 7
        grid[1 * StepCount + 2] = true;
        grid[1 * StepCount + 4] = true;
        grid[1 * StepCount + 7] = true;
        // Warm bass hum: steps 0, 4
        grid[2 * StepCount + 0] = true;
        grid[2 * StepCount + 4] = true;
        return grid;
    }

    public HouseSnapshot Read()
    {
        lock (gate)
        {
            var changed = AdvanceLocked();
            if (changed || cached is null)
                cached = SnapshotLocked();
            return cached;
        }
    }

    public HouseSnapshot ToggleBreaker(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            blackout = !blackout;
            RecordVisitorLocked(visitor, BreakerX, BreakerY);
            SetCueLocked("breaker", blackout ? "Main breaker pulled. Emergency lamps on." : "Power restored across No. 7.");
            return CommitLocked();
        }
    }

    public HouseSnapshot CycleRoomMood(RoomId room, string? visitor)
    {
        lock (gate)
        {
            if (!Enum.IsDefined(room)) return SnapshotLocked();
            AdvanceLocked();
            RoomMood next = NextMood(GetMoodLocked(room));
            switch (room)
            {
                case RoomId.Attic:
                    atticMood = next;
                    RecordVisitorLocked(visitor, AtticLampX, AtticLampY);
                    break;
                case RoomId.Radio:
                    radioMood = next;
                    RecordVisitorLocked(visitor, RadioLampX, RadioLampY);
                    break;
                case RoomId.Greenhouse:
                    greenhouseMood = next;
                    RecordVisitorLocked(visitor, GreenhouseLampX, GreenhouseLampY);
                    break;
                case RoomId.Basement:
                    basementMood = next;
                    RecordVisitorLocked(visitor, BasementLampX, BasementLampY);
                    break;
            }
            SetCueLocked("switch", $"{room} lamp set to {MoodCaption(room, next)}.");
            return CommitLocked();
        }
    }

    public HouseSnapshot ToggleDome(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            domeOpen = !domeOpen;
            RecordVisitorLocked(visitor, DomeX, DomeY);
            SetCueLocked("dome", domeOpen
                ? rainOn ? "Dome rolled open. Rain is pouring into the observatory." : "Observatory dome rolled open."
                : "Observatory dome latched shut.");
            return CommitLocked();
        }
    }

    public HouseSnapshot SlewTelescope(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            telescope = telescope switch
            {
                SkyTarget.Moon => SkyTarget.Saturn,
                SkyTarget.Saturn => SkyTarget.Comet,
                _ => SkyTarget.Moon,
            };
            RecordVisitorLocked(visitor, TelescopeX, TelescopeY);
            SetCueLocked("lever", SlewCaptionLocked());
            return CommitLocked();
        }
    }

    public (HouseSnapshot Snapshot, int? LaunchedId) SendCapsule(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            RecordVisitorLocked(visitor, SendPlungerX, SendPlungerY);
            if (capsules.Count >= MaxCapsules)
            {
                SetCueLocked("switch", "Pneumatic tubes are full. Wait for delivery.");
                return (CommitLocked(), null);
            }
            int id = nextCapsuleId++;
            capsules.Add((id, 0.0));
            SetCueLocked("capsule", $"Capsule #{id} shot down the tubes.");
            return (CommitLocked(), id);
        }
    }

    public HouseSnapshot ToggleDeck(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            deckPlaying = !deckPlaying;
            stepAccumulator = 0;
            RecordVisitorLocked(visitor, DeckX, DeckY);
            SetCueLocked("switch", deckPlaying ? "Tape deck rolling." : "Tape deck paused.");
            return CommitLocked();
        }
    }

    public HouseSnapshot ToggleStep(int voice, int step, string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            if (voice < 0 || voice >= VoiceCount || step < 0 || step >= StepCount)
                return cached ?? SnapshotLocked();
            int index = voice * StepCount + step;
            bool on = !pattern[index];
            pattern[index] = on;
            RecordVisitorLocked(visitor, DeckX, DeckY);
            SetCueLocked("step", $"{VoiceLabels[voice]} step {step + 1} {(on ? "on" : "off")}.");
            return CommitLocked();
        }
    }

    public HouseSnapshot ToggleRain(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            rainOn = !rainOn;
            RecordVisitorLocked(visitor, RainLeverX, RainLeverY);
            SetCueLocked("lever", rainOn
                ? domeOpen ? "Rain beating on the glasshouse, and through the open dome." : "Rain beating on the glasshouse."
                : "Glasshouse storm cleared.");
            return CommitLocked();
        }
    }

    public HouseSnapshot PetCat(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            catAwake = true;
            catRemainingSeconds = CatAwakeSeconds;
            catLine = CatLines[catLineIndex % CatLines.Length];
            catLineIndex++;
            RecordVisitorLocked(visitor, CatX, CatY);
            SetCueLocked("cat", $"The window cat goes \"{catLine}\"");
            return CommitLocked();
        }
    }

    public HouseSnapshot CrankBoiler(string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            valveAngle += 60;
            pressure += PressurePerCrank;
            RecordVisitorLocked(visitor, BoilerWheelX, BoilerWheelY);
            if (pressure >= MaxPressure)
            {
                blowoffs++;
                pressure = ReliefResetPressure;
                steamBurst = true;
                steamRemainingSeconds = SteamBurstSeconds;
                SetCueLocked("steam", $"Relief whistle popped! Blowoff #{blowoffs}.");
            }
            else
            {
                SetCueLocked("valve", $"Boiler pressure at {(int)Math.Round(pressure)} PSI.");
            }
            return CommitLocked();
        }
    }

    public HouseSnapshot SetStarNote(int index, string? text, string? visitor)
    {
        lock (gate)
        {
            AdvanceLocked();
            if (index < 0 || index >= StarCount)
                return cached ?? SnapshotLocked();
            string cleaned = SanitizeNote(text);
            stars[index] = new(index, cleaned);
            var (sx, sy) = StarPositions[index];
            RecordVisitorLocked(visitor, sx, sy);
            SetCueLocked("star", string.IsNullOrEmpty(cleaned)
                ? $"Star {index + 1} wiped clear."
                : $"Etched star {index + 1}: \"{cleaned}\"");
            return CommitLocked();
        }
    }

    public HouseSnapshot TouchVisitor(string visitor, double x, double y)
    {
        lock (gate)
        {
            AdvanceLocked();
            RecordVisitorLocked(visitor, x, y);
            return CommitLocked();
        }
    }

    private bool AdvanceLocked()
    {
        long now = time.GetTimestamp();
        double elapsed = time.GetElapsedTime(lastTick, now).TotalSeconds;
        if (elapsed <= 0) return false;
        lastTick = now;

        bool changed = false;

        // Advance tape deck sequencer.
        if (deckPlaying && !blackout && dripRemainingSeconds <= 0)
        {
            stepAccumulator += elapsed;
            int steps = 0;
            while (stepAccumulator >= StepDurationSeconds && steps < 4)
            {
                stepAccumulator -= StepDurationSeconds;
                deckStep = (deckStep + 1) % StepCount;
                steps++;
                changed = true;
            }
            if (stepAccumulator >= StepDurationSeconds)
                stepAccumulator %= StepDurationSeconds;
            if (steps > 0)
            {
                var tokens = ActiveVoicesTokenLocked(deckStep);
                if (tokens.Length > 0)
                    SetCueLocked("step:" + tokens, lastCue.Caption);
            }
        }

        // The radio booth stays silent while it splutters.
        if (dripRemainingSeconds > 0)
        {
            dripRemainingSeconds -= elapsed;
            if (dripRemainingSeconds <= 0) dripRemainingSeconds = 0;
            changed = true;
        }

        // Rain through an open dome floods the attic. A full puddle drips into the radio booth.
        if (domeOpen && rainOn)
        {
            double before = leakSeconds;
            leakSeconds = Math.Min(MaxPuddle * LeakSecondsPerPuddle + 2, leakSeconds + elapsed);
            if (before < MaxPuddle * LeakSecondsPerPuddle && leakSeconds >= MaxPuddle * LeakSecondsPerPuddle)
            {
                dripRemainingSeconds = DripSeconds;
                SetCueLocked("drip", "Water drips through the attic floor. The radio booth splutters.");
            }
            changed = true;
        }
        else if (leakSeconds > 0)
        {
            int oldPuddle = PuddleLocked();
            leakSeconds = Math.Max(0, leakSeconds - elapsed * 0.5);
            if (PuddleLocked() != oldPuddle) changed = true;
        }

        // Advance pneumatic capsules. A hot boiler speeds them up, and each one rattles past the window cat.
        if (capsules.Count > 0)
        {
            double delta = elapsed / CapsuleTravelSeconds * TubeSpeedLocked();
            for (int i = capsules.Count - 1; i >= 0; i--)
            {
                var (id, prog) = capsules[i];
                double next = prog + delta;
                if (prog < CatPassProgress && next >= CatPassProgress)
                {
                    catAwake = true;
                    catRemainingSeconds = CatAwakeSeconds;
                    catLine = TubeSpeedLocked() >= 1.5 ? "*fur on end!*" : "*ears swivel*";
                    SetCueLocked("cat", "The window cat's ears snap round as a capsule whistles past.");
                }
                if (next >= 1.0)
                {
                    capsules.RemoveAt(i);
                    deliveredCount++;
                    SetCueLocked("arrive", $"Capsule #{id} arrived in the basement.");
                }
                else
                {
                    capsules[i] = (id, next);
                }
            }
            changed = true;
        }

        // Gently vent boiler pressure.
        if (pressure > MinPressure)
        {
            int oldPsi = (int)Math.Round(pressure);
            pressure = Math.Max(MinPressure, pressure - elapsed * VentRatePsiPerSecond);
            if ((int)Math.Round(pressure) != oldPsi)
                changed = true;
        }

        // Steam burst cooldown.
        if (steamBurst)
        {
            steamRemainingSeconds -= elapsed;
            if (steamRemainingSeconds <= 0)
            {
                steamBurst = false;
                steamRemainingSeconds = 0;
                changed = true;
            }
        }

        // Sleeping cat cooldown.
        if (catAwake)
        {
            catRemainingSeconds -= elapsed;
            if (catRemainingSeconds <= 0)
            {
                catAwake = false;
                catRemainingSeconds = 0;
                changed = true;
            }
        }

        // Prune idle visitor fireflies.
        if (visitors.Count > 0)
        {
            List<string>? expired = null;
            foreach (var (id, entry) in visitors)
            {
                if (time.GetElapsedTime(entry.LastSeenTick, now).TotalSeconds > FireflyIdleSeconds)
                    (expired ??= []).Add(id);
            }
            if (expired is not null)
            {
                foreach (var id in expired) visitors.Remove(id);
                changed = true;
            }
        }

        if (changed) revision++;
        return changed;
    }

    private double TubeSpeedLocked() =>
        1.0 + (MaxTubeSpeed - 1.0) * Math.Clamp((pressure - MinPressure) / (MaxPressure - MinPressure), 0, 1);

    private int PuddleLocked() => Math.Min(MaxPuddle, (int)(leakSeconds / LeakSecondsPerPuddle));

    private int FogLocked()
    {
        if (steamBurst) return 3;
        int psi = (int)Math.Round(pressure);
        int level = psi >= 90 ? 3 : psi >= 72 ? 2 : psi >= FogStartPressure ? 1 : 0;
        return rainOn ? Math.Max(0, level - 1) : level;
    }

    private int HeatLocked()
    {
        int psi = (int)Math.Round(pressure);
        return psi >= 90 ? 3 : psi >= 72 ? 2 : psi >= HeatStartPressure ? 1 : 0;
    }

    /// <summary>The star that the telescope can see. The dome must be open and the sky clear.</summary>
    private int ScopedStarLocked() => domeOpen && !rainOn
        ? telescope switch { SkyTarget.Moon => 0, SkyTarget.Saturn => 2, _ => 3 }
        : -1;

    private string SlewCaptionLocked()
    {
        int star = ScopedStarLocked();
        if (star < 0)
            return domeOpen ? $"Telescope slewed to {telescope}, but rain streaks the lens." : $"Telescope slewed to {telescope}. The dome is shut.";
        string note = stars[star].Text;
        string target = telescope switch { SkyTarget.Moon => "the Moon", SkyTarget.Saturn => "Saturn", _ => "the comet" };
        return note.Length > 0
            ? $"Telescope finds star {star + 1}, in line with {target}: \"{note}\""
            : $"Telescope finds star {star + 1}, in line with {target}. Nobody has etched it yet.";
    }

    private string ActiveVoicesTokenLocked(int step)
    {
        List<int> active = [];
        for (int v = 0; v < VoiceCount; v++)
            if (pattern[v * StepCount + step])
                active.Add(v);
        return string.Join(',', active);
    }

    private int CurrentVuLocked()
    {
        if (!deckPlaying || blackout || dripRemainingSeconds > 0) return 0;
        int count = 0;
        for (int v = 0; v < VoiceCount; v++)
            if (pattern[v * StepCount + deckStep])
                count++;
        return count;
    }

    private void RecordVisitorLocked(string? rawId, double x, double y)
    {
        if (string.IsNullOrWhiteSpace(rawId)) return;
        string id = rawId.Trim();
        if (id.Length > 12) id = id[..12];
        long now = time.GetTimestamp();
        if (visitors.TryGetValue(id, out var existing))
        {
            existing.X = x;
            existing.Y = y;
            existing.LastSeenTick = now;
            return;
        }
        if (visitors.Count >= MaxFireflies)
        {
            string? oldestKey = null;
            long oldestTick = long.MaxValue;
            foreach (var (k, v) in visitors)
            {
                if (v.LastSeenTick < oldestTick)
                {
                    oldestTick = v.LastSeenTick;
                    oldestKey = k;
                }
            }
            if (oldestKey is not null) visitors.Remove(oldestKey);
        }
        visitors[id] = new VisitorEntry
        {
            X = x,
            Y = y,
            Hue = HueFor(id),
            LastSeenTick = now,
        };
    }

    private static int HueFor(string id)
    {
        int hash = 17;
        foreach (char c in id) hash = hash * 31 + c;
        int[] palette = [38, 165, 198, 28, 342, 82];
        return palette[Math.Abs(hash) % palette.Length];
    }

    private void SetCueLocked(string tokens, string caption)
    {
        cueSeq++;
        lastCue = new AudioCue(cueSeq, tokens, caption);
    }

    private RoomMood GetMoodLocked(RoomId room) => room switch
    {
        RoomId.Attic => atticMood,
        RoomId.Radio => radioMood,
        RoomId.Greenhouse => greenhouseMood,
        RoomId.Basement => basementMood,
        _ => RoomMood.Warm,
    };

    private static RoomMood NextMood(RoomMood mood) => mood switch
    {
        RoomMood.Warm => RoomMood.Alt,
        RoomMood.Alt => RoomMood.Off,
        _ => RoomMood.Warm,
    };

    private static string MoodCaption(RoomId room, RoomMood mood) => (room, mood) switch
    {
        (_, RoomMood.Off) => "off",
        (RoomId.Attic, RoomMood.Alt) => "moonlight",
        (RoomId.Radio, RoomMood.Alt) => "darkroom red",
        (RoomId.Greenhouse, RoomMood.Alt) => "grow-lamp amber",
        (RoomId.Basement, RoomMood.Alt) => "ember glow",
        _ => "warm tungsten",
    };

    private static string SanitizeNote(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var chars = text.Trim().Where(c => !char.IsControl(c)).ToArray();
        string clean = new string(chars).Trim();
        return clean.Length > MaxStarNoteLength ? clean[..MaxStarNoteLength].TrimEnd() : clean;
    }

    private HouseSnapshot CommitLocked()
    {
        revision++;
        cached = SnapshotLocked();
        return cached;
    }

    private HouseSnapshot SnapshotLocked() => new(
        Revision: revision,
        Blackout: blackout,
        AtticMood: atticMood,
        RadioMood: radioMood,
        GreenhouseMood: greenhouseMood,
        BasementMood: basementMood,
        DomeOpen: domeOpen,
        Telescope: telescope,
        DeckPlaying: deckPlaying,
        DeckStep: deckStep,
        Pattern: [.. pattern],
        VuLevel: CurrentVuLocked(),
        RainOn: rainOn,
        CatAwake: catAwake,
        CatLine: catLine,
        BoilerPressure: (int)Math.Round(pressure),
        ValveAngle: valveAngle,
        SteamBurst: steamBurst,
        Blowoffs: blowoffs,
        Capsules: [.. capsules.Select(c => new Capsule(c.Id, c.Progress))],
        DeliveredCount: deliveredCount,
        Stars: [.. stars],
        Fireflies: [.. visitors.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => new Firefly(v.Key, v.Value.X, v.Value.Y, v.Value.Hue))],
        LastCue: lastCue,
        TubeSpeed: Math.Round(TubeSpeedLocked(), 2),
        FogLevel: FogLocked(),
        HeatLevel: HeatLocked(),
        Puddle: PuddleLocked(),
        Dripping: dripRemainingSeconds > 0,
        ScopedStar: ScopedStarLocked());
}
