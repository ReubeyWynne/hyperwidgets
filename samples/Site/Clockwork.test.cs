using System.Text;
using Clockwork;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Site;
using Site.Pages;

namespace Hyper.Tests;

public sealed class ClockworkTests
{
    private sealed class FakeClock : TimeProvider
    {
        public long Tick { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Tick;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(1_700_000_000).AddMilliseconds(Tick);
    }

    [Fact]
    public void CapsuleLaunchesTravelsCapsAtThreeAndArrives()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);

        var (s1, id1) = world.SendCapsule("v1");
        var (s2, id2) = world.SendCapsule("v1");
        var (s3, id3) = world.SendCapsule("v2");
        var (s4, id4) = world.SendCapsule("v2");

        Assert.NotNull(id1);
        Assert.NotNull(id2);
        Assert.NotNull(id3);
        Assert.Null(id4);
        Assert.Equal(3, s4.Capsules.Length);
        Assert.Equal(0, s1.DeliveredCount);

        clock.Tick = 3200; // halfway (6.4s travel)
        var mid = world.Read();
        Assert.Equal(3, mid.Capsules.Length);
        Assert.InRange(mid.Capsules[0].Progress, 0.49 * s4.TubeSpeed, 0.51 * s4.TubeSpeed); // a warm boiler speeds the tubes up

        clock.Tick = 6500; // past end
        var done = world.Read();
        Assert.Empty(done.Capsules);
        Assert.Equal(3, done.DeliveredCount);
        Assert.Equal("arrive", done.LastCue.Tokens);
    }

    [Fact]
    public void BoilerCranksRotateWheelBlowOffAt100AndVent()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);

        var s0 = world.Read();
        Assert.Equal(36, s0.BoilerPressure);
        Assert.Equal(0, s0.ValveAngle);

        var s1 = world.CrankBoiler("a1"); // 58
        var s2 = world.CrankBoiler("a1"); // 80
        Assert.Equal(120, s2.ValveAngle);
        Assert.Equal(80, s2.BoilerPressure);
        Assert.False(s2.SteamBurst);

        var pop = world.CrankBoiler("a1"); // 102 -> relief whistle
        Assert.Equal(180, pop.ValveAngle);
        Assert.Equal(1, pop.Blowoffs);
        Assert.Equal(ClockworkWorld.ReliefResetPressure, pop.BoilerPressure);
        Assert.True(pop.SteamBurst);
        Assert.Equal("steam", pop.LastCue.Tokens);

        clock.Tick = 2000; // steam clears and vents down to MinPressure
        var after = world.Read();
        Assert.False(after.SteamBurst);
        Assert.Equal(ClockworkWorld.MinPressure, after.BoilerPressure);
    }

    [Fact]
    public void SequencerTicksWhenPlayingAndPausesWhenStoppedOrBlackout()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);

        var start = world.Read();
        Assert.True(start.DeckPlaying);
        Assert.Equal(0, start.Deck.StepAt(clock.GetUtcNow()));

        clock.Tick = 360;
        Assert.Equal(1, world.Read().Deck.StepAt(clock.GetUtcNow()));

        world.ToggleStep(0, 1, "b1");
        Assert.True(world.Read().StepActive(0, 1));

        world.ToggleDeck("b1");
        clock.Tick = 1400;
        Assert.Equal(1, world.Read().Deck.StepAt(clock.GetUtcNow()));

        world.ToggleDeck("b1");
        world.ToggleBreaker("b1"); // blackout pauses sequencer
        Assert.True(world.Read().Blackout);
        clock.Tick = 3000;
        Assert.Equal(1, world.Read().Deck.StepAt(clock.GetUtcNow()));
    }

    [Fact]
    public void RoomMoodsCatStarsAndFirefliesBehaveDeterministically()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);

        var m1 = world.CycleRoomMood(RoomId.Radio, "p1");
        Assert.Equal(RoomMood.Alt, m1.RadioMood);
        var m2 = world.CycleRoomMood(RoomId.Radio, "p1");
        Assert.Equal(RoomMood.Off, m2.RadioMood);
        var m3 = world.CycleRoomMood(RoomId.Radio, "p1");
        Assert.Equal(RoomMood.Warm, m3.RadioMood);

        var cat = world.PetCat("p2");
        Assert.True(cat.CatAwake);
        Assert.NotEmpty(cat.CatLine);
        clock.Tick = 5000;
        Assert.False(world.Read().CatAwake);

        var longNote = new string('x', 80) + "\n\t!";
        var star = world.SetStarNote(1, longNote, "p3");
        Assert.Equal(ClockworkWorld.MaxStarNoteLength, star.Stars[1].Text.Length);
        Assert.Equal(3, star.Fireflies.Length);

        clock.Tick = 52_000; // idle fireflies expire after 45s
        Assert.Empty(world.Read().Fireflies);
    }


    [Fact]
    public void BoilerPressureSpeedsUpCapsulesInTheTubes()
    {
        var calmClock = new FakeClock();
        var calm = new ClockworkWorld(calmClock);
        var hotClock = new FakeClock();
        var hot = new ClockworkWorld(hotClock);

        hot.CrankBoiler("h1");
        var hotStart = hot.CrankBoiler("h1");
        Assert.Equal(80, hotStart.BoilerPressure);
        Assert.True(hotStart.TubeSpeed > calm.Read().TubeSpeed);
        Assert.InRange(calm.Read().TubeSpeed, 1.0, ClockworkWorld.MaxTubeSpeed);

        calm.SendCapsule("c1");
        hot.SendCapsule("h1");
        calmClock.Tick = 2000;
        hotClock.Tick = 2000;

        double calmProgress = calm.Read().Capsules[0].Progress;
        double hotProgress = hot.Read().Capsules[0].Progress;
        Assert.True(hotProgress > calmProgress + 0.1, $"hot {hotProgress:0.000} vs calm {calmProgress:0.000}");
    }

    [Fact]
    public void BoilerHeatFogsTheConservatoryAndRainWashesItClear()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);
        Assert.Equal(0, world.Read().FogLevel);
        Assert.Equal(0, world.Read().HeatLevel);

        world.CrankBoiler("f1"); // 58 psi
        Assert.Equal(1, world.Read().FogLevel);
        var hot = world.CrankBoiler("f1"); // 80 psi
        Assert.Equal(2, hot.FogLevel);
        Assert.Equal(2, hot.HeatLevel);

        var rainy = world.ToggleRain("f1");
        Assert.Equal(1, rainy.FogLevel);

        world.ToggleRain("f1");
        var pop = world.CrankBoiler("f1"); // 102 -> relief whistle
        Assert.True(pop.SteamBurst);
        Assert.Equal(3, pop.FogLevel);

        clock.Tick = 2500; // steam burst ends and pressure has fallen back
        Assert.Equal(0, world.Read().FogLevel);
    }

    [Fact]
    public void OpenDomeInRainFloodsTheAtticAndDripsIntoTheRadioBooth()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);
        world.ToggleRain("d1");
        world.ToggleDome("d1");
        Assert.Equal(0, world.Read().Puddle);

        clock.Tick = 5000;
        Assert.Equal(1, world.Read().Puddle);
        Assert.False(world.Read().Dripping);

        clock.Tick = 13_000;
        var flooded = world.Read();
        Assert.Equal(ClockworkWorld.MaxPuddle, flooded.Puddle);
        Assert.True(flooded.Dripping);
        Assert.Equal("drip", flooded.LastCue.Tokens);
        Assert.NotNull(flooded.Deck.PausedAt);

        clock.Tick = 14_000; // the sequencer stays silent while the radio splutters
        Assert.Equal(flooded.Deck, world.Read().Deck);

        clock.Tick = 17_000;
        Assert.False(world.Read().Dripping);

        world.ToggleDome("d1"); // latching the dome lets the puddle drain
        clock.Tick = 40_000;
        Assert.Equal(0, world.Read().Puddle);
    }

    [Fact]
    public void CapsuleRattlingPastWakesTheWindowCat()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);
        world.SendCapsule("k1");

        clock.Tick = 300;
        Assert.False(world.Read().CatAwake);

        clock.Tick = 1500;
        var woke = world.Read();
        Assert.True(woke.CatAwake);
        Assert.Equal("*ears swivel*", woke.CatLine);

        var clock2 = new FakeClock();
        var fastWorld = new ClockworkWorld(clock2);
        fastWorld.CrankBoiler("k2");
        fastWorld.CrankBoiler("k2");
        fastWorld.SendCapsule("k2");
        clock2.Tick = 1000;
        Assert.Equal("*fur on end!*", fastWorld.Read().CatLine);
    }

    [Fact]
    public void CapsuleTubePassesAboveTheWindowCat()
    {
        var (x, y, _) = ClockworkScene.TubePath.Sample(ClockworkWorld.CatPassProgress);
        Assert.InRange(x, ClockworkWorld.CatX - 40, ClockworkWorld.CatX + 40);
        Assert.InRange(y, 300, 330);
    }

    [Fact]
    public void TelescopeRevealsEtchedStarNotesOnlyUnderAClearOpenDome()
    {
        var clock = new FakeClock();
        var world = new ClockworkWorld(clock);

        Assert.Equal(-1, world.Read().ScopedStar);
        var shut = world.SlewTelescope("t1"); // Moon -> Saturn, dome shut
        Assert.Equal(-1, shut.ScopedStar);
        Assert.Contains("dome is shut", shut.LastCue.Caption);

        world.ToggleDome("t1");
        Assert.Equal(2, world.Read().ScopedStar); // Saturn
        var comet = world.SlewTelescope("t1");
        Assert.Equal(3, comet.ScopedStar);
        Assert.Contains("Watch the boiler at 100 PSI", comet.LastCue.Caption);

        var moon = world.SlewTelescope("t1");
        Assert.Equal(0, moon.ScopedStar);
        Assert.Contains("Orion's belt", moon.LastCue.Caption);

        world.SetStarNote(2, "", "t1"); // star 3 was never etched
        world.SlewTelescope("t1"); // Moon -> Saturn
        Assert.Contains("Nobody has etched it", world.Read().LastCue.Caption);

        world.ToggleRain("t1");
        var wet = world.Read();
        Assert.Equal(-1, wet.ScopedStar);
    }

    [Fact]
    public async Task ClockworkPageRendersStandaloneWithoutSiteShellAndPassesTemplateVerify()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ClockworkWorld(new FakeClock()));
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options =>
        {
            SiteUi.Configure(options);
            options.UseInteractiveViewer();
            options.AddJsonTypes(SiteJson.Default);
            options.VerifyTemplates = true;
        });
        await using var provider = services.BuildServiceProvider();

        var world = provider.GetRequiredService<ClockworkWorld>();
        var origin = provider.GetRequiredService<SiteOrigin>();
        var page = new ClockworkPage(origin, world.Read(), "abc123");

        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Method = "GET";
        http.Request.Path = "/clockwork";
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);

        var html = Encoding.UTF8.GetString(body.ToArray());
        Assert.True(http.Response.StatusCode == 200, $"Status {http.Response.StatusCode}:\n{html}");
        Assert.Contains("id=\"cw-house\"", html);
        Assert.Contains("id=\"cw-view\"", html);
        Assert.Contains("id=\"cw-house-center\"", html);
        Assert.Contains("id=\"cw-mob-entry\"", html);
        Assert.Contains("id=\"cw-room-attic\"", html);
        Assert.Contains("id=\"cw-room-radio\"", html);
        Assert.Contains("id=\"cw-room-greenhouse\"", html);
        Assert.Contains("id=\"cw-room-basement\"", html);
        Assert.Contains("cw-rail-tabs-mobile", html);
        Assert.DoesNotContain("id=\"cw-mobile-desk\"", html);
        Assert.Contains("id=\"cw-audio-cue\"", html);
        Assert.Contains("data-cw-cue=", html);
        Assert.DoesNotContain("id=\"site-nav\"", html);
        Assert.DoesNotContain("class=\"site-brand-row\"", html);
    }

    [Fact]
    public async Task ClockworkPatchFragmentsRenderCleanlyAlone()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ClockworkWorld(new FakeClock()));
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options =>
        {
            SiteUi.Configure(options);
            options.UseInteractiveViewer();
            options.AddJsonTypes(SiteJson.Default);
            options.VerifyTemplates = true;
        });
        await using var provider = services.BuildServiceProvider();

        var world = provider.GetRequiredService<ClockworkWorld>();
        var patch = ClockworkPage.SendCapsule.Handle(new("v1"), world)
            + ClockworkPage.CrankBoiler.Handle(new("v1"), world)
            + ClockworkPage.PetCat.Handle(new("v1"), world)
            + ClockworkPage.ToggleStep.Handle(new(0, 1, "v1"), world)
            + ClockworkPage.ToggleBreaker.Handle(new("v1"), world);

        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Method = "POST";
        http.Request.Path = "/clockwork/capsule/send/v1";
        using var body = new MemoryStream();
        http.Response.Body = body;
        await patch.ExecuteAsync(http);

        var sse = Encoding.UTF8.GetString(body.ToArray());
        Assert.True(http.Response.StatusCode == 200, $"Status {http.Response.StatusCode}:\n{sse}");
        Assert.Contains("cw-room-attic", sse);
        Assert.Contains("cw-room-radio", sse);
        Assert.Contains("cw-room-greenhouse", sse);
        Assert.Contains("cw-room-basement", sse);
        Assert.Contains("cw-deck-steps", sse);
        Assert.DoesNotContain("cw-mobile-desk", sse);
    }

    [Fact]
    public async Task StreamPatchesKeepThePageMatchingAFreshRender()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new ClockworkWorld(new FakeClock()));
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options =>
        {
            SiteUi.Configure(options);
            options.UseInteractiveViewer();
            options.AddJsonTypes(SiteJson.Default);
        });
        await using var provider = services.BuildServiceProvider();
        var world = provider.GetRequiredService<ClockworkWorld>();
        var origin = provider.GetRequiredService<SiteOrigin>();
        var shown = world.Read();
        var mirror = await Hyper.Testing.PatchMirror.Open(provider, () => new ClockworkPage(origin, shown, "v1"));

        // No visitor: fireflies move by signal, and the mirror doesn't run the browser's bindings.
        foreach (Func<HouseSnapshot> act in new Func<HouseSnapshot>[]
        {
            () => world.ToggleStep(0, 1, null), () => world.ToggleDeck(null), () => world.ToggleRain(null),
            () => world.ToggleDome(null), () => world.ToggleBreaker(null),
        })
        {
            var next = act();
            await mirror.Apply(ClockworkPage.Changes(shown, next, "v1"));
            shown = next;
            await mirror.AssertMatchesFreshRender();
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(349, 0)]
    [InlineData(350, 1)]
    [InlineData(2800, 0)]
    [InlineData(-1, 7)]
    public void TheDeckStepFollowsFromTheAnchor(int milliseconds, int step)
    {
        var zero = DateTimeOffset.FromUnixTimeSeconds(100);
        var deck = new Clockwork.Transport(TimeSpan.FromMilliseconds(350), 8, zero);
        Assert.Equal(step, deck.StepAt(zero.AddMilliseconds(milliseconds)));
    }

    [Fact]
    public void APausedDeckResumesOnTheSameStep()
    {
        var zero = DateTimeOffset.FromUnixTimeSeconds(100);
        var paused = new Clockwork.Transport(TimeSpan.FromMilliseconds(350), 8, zero).Pause(zero.AddMilliseconds(1100));
        Assert.Equal(3, paused.StepAt(zero.AddHours(1)));
        Assert.Equal(3, paused.Resume(zero.AddHours(1)).StepAt(zero.AddHours(1)));
    }
}
