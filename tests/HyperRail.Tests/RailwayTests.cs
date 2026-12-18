using HyperRail;

namespace HyperRail.Tests;

public class RailwayTests
{
    private static Railway Morning()
    {
        var railway = new Railway();
        railway.Advance(3600);
        return railway;
    }

    [Fact]
    public void ADayOfOperationsKeepsTracksExclusiveAndServicesMoving()
    {
        var railway = new Railway();
        HashSet<int> seen = [];
        int peak = 0;
        bool queued = false;
        HashSet<Junction> used = [];
        for (int second = 0; second < 86400; second += 5)
        {
            railway.Advance(5);
            var snapshot = railway.Read();
            peak = Math.Max(peak, snapshot.Trains.Length);
            foreach (var train in snapshot.Trains)
            {
                var id = train.Service.Id;
                seen.Add(id);
                if (train.Moving)
                {
                    Assert.Equal(id, snapshot.Blocks[new(train.Track, train.Metres / Section.BlockLength)]);
                    if (train.Metres < 420 && Junctions.Between(train.Track.From, train.Track.To) is { } exit)
                        Assert.Equal(id, snapshot.Routes[exit]);
                    if (train.Metres > train.Track.Metres - 420 && Junctions.Between(train.Track.To, train.Track.From) is { } entrance)
                        Assert.Equal(id, snapshot.Routes[entrance]);
                }
                else
                    Assert.Equal(id, snapshot.Platforms[train.Call.Platform]);
                if (train.BlockedBy is { } blocker)
                {
                    queued = true;
                    Assert.NotEqual(id, blocker);
                }
                Assert.InRange(train.Speed, 0, 20);
                Assert.True(second - train.Arrivals[0] < 3600, $"{train.Service.Code} is stuck at {second}");
            }
            Assert.Equal(seen.Count, snapshot.Completed + snapshot.Trains.Length);
            used.UnionWith(snapshot.Routes.Keys);
            Assert.All(snapshot.Blocks.Values.Concat(snapshot.Platforms.Values).Concat(snapshot.Routes.Values), id =>
                Assert.Contains(snapshot.Trains, t => t.Service.Id == id));
        }
        Assert.True(queued);
        Assert.Equal(Enum.GetValues<Junction>().Length, used.Count);
        Assert.InRange(peak, 20, 70);
        Assert.True(railway.Read().Completed > 1750);
    }

    [Fact]
    public void SplittingTimeAndInspectingForecastsDoesNotChangeTheWorld()
    {
        var railway = Morning();
        var snapshot = railway.Read();
        var control = new Railway();
        control.Advance(3700);
        foreach (var train in snapshot.Trains.Where(t => t.CanHold))
            railway.PreviewHold(train.Stop);
        railway.Advance(100);
        Assert.Equal(control.Read().Trains.Select(Key), railway.Read().Trains.Select(Key));
        Assert.Equal(3600, snapshot.Seconds);
        static object Key(Train t) => (t.Service.Id, t.Index, t.Metres, t.Speed, t.Delay, t.BlockedBy, t.HoldUntil);
    }

    [Fact]
    public void APlatformHoldCanDelayAnotherTrainAndTheForecastMatchesActualDepartures()
    {
        var railway = Morning();
        var forecast = railway.Read().Trains.Where(t => t.CanHold)
            .Select(t => (t.Stop, Effects: railway.PreviewHold(t.Stop))).First(x => x.Effects.Length > 1);
        Assert.True(railway.Hold(forecast.Stop));
        var control = Morning();
        var effect = forecast.Effects[1];
        Assert.NotEqual(forecast.Stop.Train, effect.Service.Id);
        Assert.Equal(effect.Held, Departure(railway, effect));
        Assert.Equal(effect.Normal, Departure(control, effect));

        static int Departure(Railway world, Consequence change)
        {
            for (var i = 0; i < 1200; i++)
            {
                world.Advance(1);
                var frame = world.Read();
                if (frame.Trains.Any(t => t.Service.Id == change.Service.Id && t.Metres == 1 &&
                    t.Service.Calls[t.Index].Platform == change.Platform)) return frame.Seconds - 1;
            }
            throw new InvalidOperationException("No departure within the forecast window.");
        }
    }

    [Fact]
    public void AHoldExpiresAndCannotBeExtendedOrReappliedToAnotherStop()
    {
        var railway = Morning();
        var train = railway.Read().Trains.First(t => t.CanHold);
        Assert.False(railway.Hold(new(-1, 0)));
        Assert.False(railway.Hold(new(train.Service.Id, train.Next + 1)));
        Assert.True(railway.Hold(train.Stop));
        Assert.False(railway.Hold(train.Stop));
        railway.Advance(1200);
        Assert.DoesNotContain(railway.Read().Trains, t => t.Stop == train.Stop);
        Assert.False(railway.Release(train.Stop));
        Assert.False(railway.Hold(train.Stop));
    }

    [Fact]
    public void ReleasingAnApproachingTrainRestoresAutomaticOperation()
    {
        var railway = Morning();
        var train = railway.Read().Trains.First(t => t.Moving && t.CanHold);
        Assert.True(railway.Hold(train.Stop));
        Assert.True(railway.Release(train.Stop));
        Assert.False(railway.Release(train.Stop));
        Assert.False(railway.Hold(train.Stop));
        railway.Advance(900);
        Assert.DoesNotContain(railway.Read().Trains, t => t.Stop == train.Stop);
    }
}
