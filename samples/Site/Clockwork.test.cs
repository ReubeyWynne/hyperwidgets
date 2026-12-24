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
        Assert.InRange(mid.Capsules[0].Progress, 0.49, 0.51);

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
        Assert.Equal(0, start.DeckStep);

        clock.Tick = 360;
        Assert.Equal(1, world.Read().DeckStep);

        world.ToggleStep(0, 1, "b1");
        Assert.True(world.Read().StepActive(0, 1));

        world.ToggleDeck("b1");
        clock.Tick = 1400;
        Assert.Equal(1, world.Read().DeckStep);

        world.ToggleDeck("b1");
        world.ToggleBreaker("b1"); // blackout pauses sequencer
        Assert.True(world.Read().Blackout);
        clock.Tick = 3000;
        Assert.Equal(1, world.Read().DeckStep);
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
}
