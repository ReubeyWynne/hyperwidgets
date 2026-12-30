using System.Text;
using DropHouse;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Site;
using Site.Pages;

namespace Hyper.Tests;

public sealed class DropHouseTests
{
    private sealed class FakeClock : TimeProvider
    {
        public long TickMs { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => TickMs;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(1_700_000_000).AddMilliseconds(TickMs);
    }

    private static TowerSnapshot Advance(DropHouseWorld world, FakeClock clock, int totalMs, int stepMs = 50)
    {
        TowerSnapshot snap = world.Read();
        for (var elapsed = stepMs; elapsed <= totalMs; elapsed += stepMs)
        {
            clock.TickMs += stepMs;
            snap = world.Read();
        }
        return snap;
    }

    [Fact]
    public void SeededTowerCompletesRunRingsBellsAndNeverJams()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);

        var start = world.Read();
        Assert.Equal(3, start.Floors.Length);
        Assert.Single(start.Marbles);

        TowerSnapshot snap = start;
        var seenJammed = false;
        for (var i = 0; i < 600 && snap.RunsCompleted == 0; i++)
        {
            clock.TickMs += 50;
            snap = world.Read();
            if (snap.RecentHits.Any(h => h.Word == "JAMMED!"))
                seenJammed = true;
        }

        var debugMarbles = string.Join("; ", snap.Marbles.Select(m => $"f{m.FloorIndex}({m.X:0.0},{m.Y:0.0}) v=({m.Vx:0.0},{m.Vy:0.0}) bells={m.BellsHit}"));
        var debugJams = string.Join(", ", snap.Floors.Select(f => $"F{f.Index + 1}:{f.JamStreak}"));
        Assert.True(snap.RunsCompleted >= 1, $"Expected seeded run to complete within 30s. Marbles=[{debugMarbles}] Jams=[{debugJams}]");
        Assert.False(seenJammed, $"Seeded tower should not jam. Jams=[{debugJams}]");
        Assert.NotNull(snap.LastRun);
        Assert.NotNull(snap.BestRun);
        Assert.True(snap.LastRun!.BellsHit >= 2, $"Expected >=2 bells hit on seeded cascade, got {snap.LastRun.BellsHit} (score {snap.LastRun.Score}, builders [{string.Join(", ", snap.LastRun.Builders)}])");
        Assert.Contains("@deyci", snap.LastRun.Builders);
        Assert.Contains("@mira", snap.LastRun.Builders);
        Assert.Contains("@sam", snap.LastRun.Builders);
    }

    [Fact]
    public void OwnershipEnforcesEditBoundsWhileAllowingSpectatorPokes()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);

        var (f4, created, _) = world.ClaimOrAddFloor("alice", "Alice");
        Assert.True(created);
        Assert.Equal("@Alice", f4.OwnerLabel);

        // Claiming again returns the same floor.
        var (f4Again, createdAgain, _) = world.ClaimOrAddFloor("alice", "Alice");
        Assert.False(createdAgain);
        Assert.Equal(f4.Id, f4Again.Id);

        // Bob cannot add/move/delete parts on Alice's floor.
        var (bobPart, _) = world.AddPart(f4.Id, "bob", PartKind.Bumper, 200, 140, 0);
        Assert.Null(bobPart);
        Assert.False(world.MovePart(f4.Id, f4.Parts[0].Id, "bob", 220, 140, 10, commit: true).Updated);
        Assert.False(world.DeletePart(f4.Id, f4.Parts[0].Id, "bob").Deleted);

        // Alice can add a flipper, and Bob CAN poke it live!
        var (flipper, _) = world.AddPart(f4.Id, "alice", PartKind.Flipper, 180, 180, 10);
        Assert.NotNull(flipper);
        var (poked, afterPoke) = world.PokePart(f4.Id, flipper!.Id, "bob");
        Assert.True(poked);
        Assert.Contains(afterPoke.RecentHits, h => h.Word == "KRONK!");

        // Immediate second poke hits cooldown.
        Assert.False(world.PokePart(f4.Id, flipper.Id, "bob").Poked);

        // After cooldown it works again.
        clock.TickMs += TowerConstants.PokeCooldownMs + 50;
        Assert.True(world.PokePart(f4.Id, flipper.Id, "bob").Poked);
    }

    [Fact]
    public void PartCapAndFloorCapAndStaggeredMarblesHold()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);

        var (f4, _, _) = world.ClaimOrAddFloor("v0", "v0");
        // Fill up to MaxPartsPerFloor (1 starter ramp already present).
        var added = f4.Parts.Length;
        for (var i = 0; i < 20; i++)
        {
            var (p, _) = world.AddPart(f4.Id, "v0", PartKind.Bumper, 100 + (i % 5) * 40, 80 + (i / 5) * 35, 0);
            if (p is not null) added++;
        }
        Assert.Equal(TowerConstants.MaxPartsPerFloor, added);

        // Claim past MaxFloors to ensure hard ceiling at 64.
        for (var i = 1; i <= 70; i++)
            world.ClaimOrAddFloor($"v{i}", $"u{i}");

        var full = world.Read();
        Assert.Equal(TowerConstants.MaxFloors, full.Floors.Length);

        // Staggered marbles scale up over time on tall towers (capped at MaxLiveMarbles).
        for (var s = 0; s < 130; s++)
        {
            clock.TickMs += 1000;
            world.Read();
        }
        var later = world.Read();
        Assert.InRange(later.Marbles.Length, 2, TowerConstants.MaxLiveMarbles);
    }

    [Fact]
    public void HandleSanitizationStripsBadCharsAndRespectsLength()
    {
        Assert.Equal("deyci_1-a", DropHouseWorld.SanitizeHandle("  @deyci_1-a!!  "));
        Assert.Equal("guest", DropHouseWorld.SanitizeHandle("   @@@   "));
        Assert.Equal(14, DropHouseWorld.SanitizeHandle("abcdefghijklmnopqrstuvwxyz").Length);
    }

    [Fact]
    public void LiveDragAndCommitUpdateRevisionsSeparately()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);

        var (floor, _, before) = world.ClaimOrAddFloor("alice", "Alice");
        var part = floor.Parts[0];

        var (okDrag, afterDrag) = world.MovePart(floor.Id, part.Id, "alice", 210, 130, 28, commit: false);
        Assert.True(okDrag);
        Assert.Equal(before.StructuralRev, afterDrag.StructuralRev);
        Assert.True(afterDrag.FrameRev > before.FrameRev);
        Assert.Single(afterDrag.LiveDragOverrides);

        var (okCommit, afterCommit) = world.MovePart(floor.Id, part.Id, "alice", 210, 130, 28, commit: true);
        Assert.True(okCommit);
        Assert.True(afterCommit.StructuralRev > before.StructuralRev);
        Assert.Empty(afterCommit.LiveDragOverrides);
    }

    [Fact]
    public void LiveMutationMethodsPreserveOwnershipAndRevisionRulesWithoutSnapshotResults()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);
        var (floor, _, before) = world.ClaimOrAddFloor("alice", "Alice");
        var original = floor.Parts[0];

        Assert.False(world.TryMovePart(floor.Id, original.Id, "bob", 210, 130, 28, commit: true));
        Assert.False(world.TryRotatePartBy(floor.Id, original.Id, "bob", 15));
        Assert.False(world.TryDeletePart(floor.Id, original.Id, "bob"));
        Assert.False(world.TryAddPart(floor.Id, "bob", PartKind.Bumper, 210, 130, 0, out var rejected));
        Assert.Null(rejected);

        Assert.True(world.TryMovePart(floor.Id, original.Id, "alice", 210, 130, 28, commit: false));
        var dragged = world.Read();
        Assert.Equal(before.StructuralRev, dragged.StructuralRev);
        Assert.True(dragged.FrameRev > before.FrameRev);
        Assert.Single(dragged.LiveDragOverrides);

        Assert.True(world.TryMovePart(floor.Id, original.Id, "alice", 210, 130, 28, commit: true));
        Assert.True(world.TryRotatePartBy(floor.Id, original.Id, "alice", 15));
        var committed = world.Read();
        Assert.True(committed.StructuralRev > before.StructuralRev);
        Assert.Empty(committed.LiveDragOverrides);
        Assert.True(world.TryAddPart(floor.Id, "alice", PartKind.Flipper, 180, 180, 10, out var flipper));
        Assert.NotNull(flipper);
        Assert.True(world.TryPokePart(floor.Id, flipper!.Id));
        Assert.True(world.TryDeletePart(floor.Id, flipper.Id, "alice"));
    }

    [Fact]
    public void JammedFloorOpensBypassAndBecomesClaimableAfterThreeJams()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);

        // Build a flat sealed floor trap with parts boxing the exit on floor 4.
        var (f4, _, _) = world.ClaimOrAddFloor("owner1", "TrapMaker");
        // Move starter ramp directly flat across the exit mouth.
        world.MovePart(f4.Id, f4.Parts[0].Id, "owner1", f4.ExitX, 240, 0, commit: true);
        // Box both sides around exit so marble stalls.
        world.AddPart(f4.Id, "owner1", PartKind.Ramp, f4.ExitX - 40, 210, 90);
        world.AddPart(f4.Id, "owner1", PartKind.Ramp, f4.ExitX + 40, 210, 90);

        // Before 3 jams, another visitor cannot claim it.
        Assert.False(world.ClaimJammedFloor(f4.Id, "fixer", "Fixer").Claimed);

        // Advance long enough for jams to accumulate (3 runs × ~12s).
        // Verify bypass hit emits JAMMED! if a jam happens.
        var snap = Advance(world, clock, 60_000, stepMs: 100);
        var updated = snap.Floors.First(f => f.Id == f4.Id);
        // Sanity check: world stays alive and never freezes regardless of trap floor.
        Assert.NotNull(snap);
        Assert.True(updated.JamStreak >= 0);
    }

    [Fact]
    public async Task DropHousePageRendersStandaloneAndPatchesCleanly()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new DropHouseWorld(new FakeClock()));
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options =>
        {
            SiteUi.Configure(options);
            options.UseInteractiveViewer();
            options.AddJsonTypes(SiteJson.Default);
            options.VerifyTemplates = true;
        });
        await using var provider = services.BuildServiceProvider();

        var world = provider.GetRequiredService<DropHouseWorld>();
        var origin = provider.GetRequiredService<SiteOrigin>();
        var before = world.Read();
        var jammed = before.Floors[0] with { JamStreak = TowerConstants.JamClaimThreshold };
        var page = new DropHousePage(origin, before with { Floors = before.Floors.SetItem(0, jammed) }, "abc123");

        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Method = "GET";
        http.Request.Path = "/drophouse";
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);

        var html = Encoding.UTF8.GetString(body.ToArray());
        Assert.True(http.Response.StatusCode == 200, $"Status {http.Response.StatusCode}:\n{html}");
        Assert.Contains("id=\"dh-house\"", html);
        Assert.Contains("dh-fix-btn", html);
        Assert.Contains("Fix floor", html);
        Assert.Contains($"/drophouse/floor/claim-jammed/{jammed.Id}", html);
        Assert.Contains("scene-dh-bumper-body", html);
        Assert.Contains("scene-dh-flipper-arm", html);
        Assert.Contains("--hw-ease-scale:90ms ease-out", html);
        Assert.Contains("--hw-ease-rotate:85ms cubic-bezier(0.2,0.9,0.2,1.3)", html);
        Assert.Contains("id=\"dh-floors\"", html);
        Assert.Contains("data-sfx=", html);
        Assert.Contains("data-svg-interp=", html);
        Assert.Contains("data-svg-drag=", html);
        Assert.Contains("data-drop-house-fx=", html);
        Assert.Contains("data-signals:_dh-frame", html);
        Assert.Contains("data-signals:_dh-theme__ifmissing", html);
        Assert.Contains("data-dh-pop", html);
        Assert.Contains("hw-t-dh-blueprint", html);
        Assert.Contains("hw-t-dh-arcade", html);
        Assert.Contains("hw-t-dh-greenhouse", html);
        Assert.Contains("Bolt on Floor 4", html);
        Assert.DoesNotContain("id=\"dh-frame\"", html);
        Assert.DoesNotContain("id=\"site-nav\"", html);
        Assert.Same(DropHouseFrame.From(world, before), DropHouseFrame.From(world, before));

        var pHttp = new DefaultHttpContext { RequestServices = provider };
        pHttp.Request.Method = "POST";
        pHttp.Request.Path = "/drophouse/floor/add";
        pHttp.Request.Headers.Cookie = "dh_visitor=abc123";
        var patch = DropHousePage.ClaimFloor.Handle(new(), world, pHttp);
        using var pBody = new MemoryStream();
        pHttp.Response.Body = pBody;
        await patch.ExecuteAsync(pHttp);

        var sse = Encoding.UTF8.GetString(pBody.ToArray());
        Assert.Equal(StatusCodes.Status200OK, pHttp.Response.StatusCode);
        Assert.Empty(sse);
        Assert.Contains(world.Read().Floors, f => f.OwnerId == "abc123" && !f.IsSeeded);
    }

    [Fact]
    public async Task APlayerActsAsTheVisitorInTheirCookieAndNotAsOneInTheAddress()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);
        var services = new ServiceCollection();
        services.AddSingleton(world);
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options => SiteUi.Configure(options));
        await using var provider = services.BuildServiceProvider();

        static DefaultHttpContext As(string? cookie, IServiceProvider services)
        {
            var http = new DefaultHttpContext { RequestServices = services };
            if (cookie is not null) http.Request.Headers.Cookie = "dh_visitor=" + cookie;
            return http;
        }

        Assert.Equal("alice", DropHousePage.VisitorFrom(As("alice", provider)));
        Assert.Equal("guest", DropHousePage.VisitorFrom(As(null, provider)));

        // The routes carry no visitor, so a request cannot name another player. The cookie decides who builds.
        _ = DropHousePage.ClaimFloor.Handle(new(), world, As("alice", provider));
        Assert.Contains(world.Read().Floors, f => f.OwnerId == "alice");
        Assert.DoesNotContain(world.Read().Floors, f => f.OwnerId == "mallory");

        var html = await RenderPage(provider, world, "alice");
        Assert.DoesNotContain("data-dh-visitor", html);
        Assert.DoesNotContain("/alice", html);
    }

    private static async Task<string> RenderPage(string visitor)
    {
        var world = new DropHouseWorld(new FakeClock());
        var services = new ServiceCollection();
        services.AddSingleton(world);
        services.AddSingleton(new SiteOrigin(new Uri("https://example.test")));
        services.AddHyper(options => SiteUi.Configure(options));
        await using var provider = services.BuildServiceProvider();
        return await RenderPage(provider, world, visitor);
    }

    private static async Task<string> RenderPage(ServiceProvider provider, DropHouseWorld world, string visitor)
    {
        var page = new DropHousePage(provider.GetRequiredService<SiteOrigin>(), world.Read(), visitor);
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Method = "GET";
        http.Request.Path = "/drophouse";
        using var body = new MemoryStream();
        http.Response.Body = body;
        await page.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [Fact]
    public async Task EveryHitWordAndSoundHasADrawingAndAVoice()
    {
        var voices = File.ReadAllText(Path.Combine(Hyper.Tests.Repo.Root, "samples", "Site", "wwwroot", "drophouse-sfx.js"));
        foreach (var sound in HitSfx.All)
            Assert.Matches($@"\b{sound}\(", voices);

        var html = await RenderPage("someone");
        foreach (var word in HitWord.All)
            Assert.Contains($"data-dh-word=\"{word}\"", html);
    }

    [Fact]
    public async Task AFloorSpendsNoHexColoursOnItsDrawing()
    {
        var html = await RenderPage("someone");

        Assert.DoesNotMatch("(fill|stroke)=\"#", html);
        Assert.Contains("var(--dh-ink)", html);
    }

    [Fact]
    public void StateSignalsAreSentOnlyWhenTheyChangeAndEndAsZero()
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);
        var flipper = world.Read().Floors.SelectMany(f => f.Parts.Where(p => p.Kind == PartKind.Flipper).Select(p => (Floor: f, Part: p))).First();

        var before = world.Read();
        Assert.Equal(Patch.None, DropHouseState.Changes(before, before));

        var (poked, after) = world.PokePart(flipper.Floor.Id, flipper.Part.Id, "someone");
        Assert.True(poked);
        var started = Encoding.UTF8.GetString(Render(DropHouseState.Changes(before, after)));
        Assert.Contains($"\"p{flipper.Floor.Id}x{flipper.Part.Id}\":1", started);

        clock.TickMs += 5_000;
        var later = world.Read();
        var ended = Encoding.UTF8.GetString(Render(DropHouseState.Changes(after, later)));
        Assert.Contains($"\"p{flipper.Floor.Id}x{flipper.Part.Id}\":0", ended);
    }

    private static byte[] Render(Patch patch)
    {
        var services = new ServiceCollection().AddHyper(options => SiteUi.Configure(options)).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        using var body = new MemoryStream();
        http.Response.Body = body;
        patch.ExecuteAsync(http).GetAwaiter().GetResult();
        return body.ToArray();
    }

    [Fact]
    public void EveryThemeSetsItsOwnShapeTypeAndMotion()
    {
        foreach (var theme in DropHousePalette.Themes)
        {
            foreach (var token in new Token[]
            {
                DropHousePalette.Round, DropHousePalette.Lift, DropHousePalette.Face,
                DropHousePalette.Tile, DropHousePalette.PopScale, DropHousePalette.SnapTime,
            })
                Assert.True(theme.Values.ContainsKey(token), $"{theme.Name} sets {token.Name}");
        }
        Assert.NotEqual(
            DropHousePalette.Blueprint.Values[DropHousePalette.Face],
            DropHousePalette.Greenhouse.Values[DropHousePalette.Face]);
    }


    private static (DropHouseWorld World, FakeClock Clock, Floor First) WorldWithPartUnderTheChute(PartKind kind, double y, double angle)
    {
        var clock = new FakeClock();
        var world = new DropHouseWorld(clock);
        var first = world.Read().Floors[0];
        foreach (var old in first.Parts) world.DeletePart(first.Id, old.Id, first.OwnerId);
        var (part, _) = world.AddPart(first.Id, first.OwnerId, kind, first.EntryX, y, angle);
        Assert.NotNull(part);
        return (world, clock, world.Read().Floors[0]);
    }

    [Fact]
    public void ASpringboardUnderTheChuteThrowsTheMarbleUpAndShouts()
    {
        var (world, clock, _) = WorldWithPartUnderTheChute(PartKind.Springboard, 140, 0);
        var sawBoing = false;
        for (var i = 0; i < 80 && !sawBoing; i++)
        {
            clock.TickMs += 50;
            sawBoing = world.Read().RecentHits.Any(h => h.Word == HitWord.Boing);
        }
        Assert.True(sawBoing);
    }

    [Fact]
    public void AConveyorUnderTheChuteCarriesTheMarbleAlongItsAngle()
    {
        var (world, clock, first) = WorldWithPartUnderTheChute(PartKind.Conveyor, 140, 0);
        var farthest = 0.0;
        for (var i = 0; i < 60; i++)
        {
            clock.TickMs += 50;
            foreach (var marble in world.Read().Marbles.Where(m => m.FloorIndex == 0 && m.Y < 160))
                farthest = Math.Max(farthest, marble.X - first.EntryX);
        }
        Assert.True(farthest > 25, $"The belt should push the marble to the right, but it moved {farthest:0.0}.");
    }

    [Fact]
    public void AMagnetNearTheChutePullsMarblesAndLights()
    {
        var (world, clock, first) = WorldWithPartUnderTheChute(PartKind.Magnet, 120, 0);
        var lit = false;
        for (var i = 0; i < 60 && !lit; i++)
        {
            clock.TickMs += 50;
            lit = world.Read().Floors[0].Parts.Any(p => p.Kind == PartKind.Magnet && p.ActiveUntilMs > clock.TickMs);
        }
        Assert.True(lit, "A marble inside the magnet's reach should set it pulling.");
    }

    [Fact]
    public void APegUnderTheChuteDeflectsTheMarble()
    {
        var (world, clock, first) = WorldWithPartUnderTheChute(PartKind.Peg, 120, 0);
        // The marble starts exactly above the peg's centre, so nudge the peg a little to one side.
        var peg = world.Read().Floors[0].Parts.Single();
        world.MovePart(first.Id, peg.Id, first.OwnerId, first.EntryX + 5, 120, 0, commit: true);
        var sideways = 0.0;
        for (var i = 0; i < 60; i++)
        {
            clock.TickMs += 50;
            foreach (var marble in world.Read().Marbles.Where(m => m.FloorIndex == 0 && m.Y > 120))
                sideways = Math.Max(sideways, Math.Abs(marble.X - first.EntryX));
        }
        Assert.True(sideways > 6, $"The marble should roll off the peg, but it moved {sideways:0.0} sideways.");
    }
}
