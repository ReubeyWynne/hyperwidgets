namespace DropHouse;

public static class TowerConstants
{
    public const double FloorWidth = 390.0;
    public const double FloorHeight = 280.0;
    public const double WallThickness = 12.0;
    public const double MarbleRadius = 9.0;
    public const double ChuteWidth = 48.0;

    public static readonly double[] ChuteSlots = [86.0, 195.0, 304.0];

    public const int MaxFloors = 64;
    public const int MaxPartsPerFloor = 12;
    public const int MaxLiveMarbles = 8;

    public const double Gravity = 680.0;
    public const double MaxSpeed = 620.0;
    public const double StepDt = 1.0 / 60.0;
    public const double MaxCatchUpSeconds = 0.25;

    public const double RampHalfThickness = 6.0;
    public const double RampDefaultLength = 104.0;
    public const double BumperRadius = 21.0;
    public const double FanRadius = 17.0;
    public const double FanWindLength = 135.0;
    public const double FanWindHalfWidth = 32.0;
    public const double FanAccel = 980.0;
    public const double FanBoostMultiplier = 1.75;
    public const double FlipperLength = 66.0;
    public const double FlipperHalfThickness = 6.5;
    public const double BellRadius = 18.0;

    public const double PegRadius = 7.0;
    public const double SpringLength = 60.0;
    public const double SpringHalfThickness = 5.0;
    public const double SpringKick = 430.0;
    public const double ConveyorLength = 96.0;
    public const double ConveyorHalfThickness = 5.5;
    public const double ConveyorSpeed = 170.0;
    public const double ConveyorAccel = 900.0;
    public const double MagnetBodyRadius = 15.0;
    public const double MagnetReach = 92.0;
    public const double MagnetAccel = 760.0;

    public const double JamSeconds = 8.0;
    public const double JamMoveRadius = 24.0;
    public const long BypassDurationMs = 1500;
    public const int JamClaimThreshold = 3;

    public const double FatigueWindowMs = 2600.0;
    public const int FatigueHits = 3;
    public const long TiredDurationMs = 4000;

    public const long ActiveFlipperMs = 260;
    public const long ActiveFanBoostMs = 1200;
    public const long ActiveBumperMs = 220;
    public const long ActiveSpringMs = 220;
    public const long ActiveMagnetMs = 160;
    public const long BellLitMs = 900;
    public const long PokeCooldownMs = 1200;

    public const double StaggerSeconds = 14.0;
    public const long RespawnDelayMs = 1200;
    public const double MaxDragImpulse = 240.0;
}
