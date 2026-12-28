using DropHouse;
using Microsoft.AspNetCore.Http;
using static Site.Pages.DropHouseScene;

namespace Site.Pages;

public sealed partial record DropHousePage(SiteOrigin Origin, TowerSnapshot State, string VisitorId) : Page
{
    private const string VisitorCookie = "dh_visitor";
    private const double PartMargin = 30;

    public override bool DocumentScroll => true;
    public override string Title => "Drop House | hyperwidgets";
    public override PageMetadata Metadata => MetadataFor(Origin, "/drophouse",
        "A shared vertical Rube Goldberg marble tower where each floor belongs to a player.");

    protected override Widget Scaffold()
    {
        var myFloor = State.Floors.FirstOrDefault(f => f.OwnerId == VisitorId && !f.IsSeeded);
        return Container(
            Center(
                Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children: [
                    HeaderBeam(State, myFloor),
                    Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children:
                        State.Floors.Select((f, idx) => FloorWidget(f, State.NowMs, VisitorId, idx == State.Floors.Length - 1)).ToArray(),
                        key: FloorsKey)
                        .Styled(DropHouseLook.Floors),
                    BottomCta(State, VisitorId, myFloor is not null),
                    CreditsWall(State),
                    SizedBox(height: 0, key: "dh-subscription")
                        .Init(Listen(new Live(), reopen: true)),
                ]).Styled(DropHouseLook.Column)),
            key: HouseId)
            .Styled(DropHouseLook.House)
            .Signals(Muted, false, ifMissing: true)
            .Signals(Following, false, ifMissing: true)
            .PersistedSignals(ActiveTheme, "scrapbook", "dh-theme")
            .Signals(HandleDraft, "", ifMissing: true)
            .Signals(SelectedFloor, 0, ifMissing: true)
            .Signals(SelectedPart, 0, ifMissing: true)
            .Signals(DropHouseFrame.From(State), ifMissing: true)
            .Signals(DragSignal, ifMissing: true)
            .Sfx(FrameSignal, Muted.Name)
            .SvgInterp(FrameSignal, Following.Name, "[data-dh-index]", "dhIndex", ".dh-m-slot", TowerConstants.FloorHeight)
            .SvgDrag(DragSignal, "[data-dh-owned]", "[data-dh-rotate]", "dh-selected", "dh-moved",
                minX: PartMargin, maxX: TowerConstants.FloorWidth - PartMargin,
                minY: PartMargin, maxY: TowerConstants.FloorHeight - PartMargin)
            .DropHouseFx(FrameSignal)
            .On(DropHouseEvent.PartSelected, e =>
            {
                SelectedFloor.Value = e.FloorId;
                SelectedPart.Value = e.PartId;
            })
            .On(DropHouseEvent.PartMoved, () => Call(new MovePart(), SignalFilter.Only(DragSignal)))
            .AttrFrom("data-dh-theme", () => ActiveTheme.Value)
            .ClassWhen("hw-t-dh-blueprint", () => ActiveTheme.Value == "blueprint")
            .ClassWhen("hw-t-dh-arcade", () => ActiveTheme.Value == "arcade")
            .ClassWhen("hw-t-dh-greenhouse", () => ActiveTheme.Value == "greenhouse")
            .ClassWhen("dh-muted", () => Muted.Value)
            .ClassWhen("dh-following", () => Following.Value);
    }

    private static string NormalizeVisitor(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "guest";
        var chars = raw.Where(char.IsAsciiLetterOrDigit).Take(12).ToArray();
        return chars.Length == 0 ? "guest" : new string(chars);
    }

    /// <summary>Reads the visitor from the HttpOnly cookie. A request without the cookie acts as the shared guest.</summary>
    public static string VisitorFrom(HttpContext http) =>
        NormalizeVisitor(http.Request.Cookies[VisitorCookie]);

    private static string ReadOrIssueVisitor(HttpContext http)
    {
        var existing = http.Request.Cookies[VisitorCookie];
        if (!string.IsNullOrWhiteSpace(existing))
            return NormalizeVisitor(existing);

        var id = Random.Shared.Next(0x100000, 0xFFFFFF).ToString("x6");
        http.Response.Cookies.Append(VisitorCookie, id, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromDays(30),
        });
        return id;
    }

    [Route("GET /drophouse", Group = "drophouse")]
    public sealed partial record Show
    {
        public static DropHousePage Handle(Show route, SiteOrigin origin, DropHouseWorld world, HttpContext http)
        {
            var visitor = ReadOrIssueVisitor(http);
            world.RegisterVisitor();
            return new(origin, world.Read(), visitor);
        }
    }

    internal static Patch Reflect(
        TowerSnapshot? previous,
        TowerSnapshot next,
        string visitorId,
        DropHouseWorld? world = null)
    {
        var patch = Patch.None;

        if (previous is null || previous.StructuralRev != next.StructuralRev)
        {
            var myFloor = next.Floors.FirstOrDefault(f => f.OwnerId == visitorId && !f.IsSeeded);
            List<Widget> updates =
            [
                HeaderBeam(next, myFloor),
                BottomCta(next, visitorId, myFloor is not null),
                CreditsWall(next),
            ];

            if (previous is null || previous.Floors.Length != next.Floors.Length || HasRemovedOrReorderedFloors(previous, next))
            {
                updates.Add(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 0, children:
                    next.Floors.Select((f, idx) => FloorWidget(f, next.NowMs, visitorId, idx == next.Floors.Length - 1)).ToArray(),
                    key: FloorsKey)
                    .Styled(DropHouseLook.Floors));
            }
            else
            {
                for (var i = 0; i < next.Floors.Length; i++)
                {
                    var f = next.Floors[i];
                    var old = previous.Floors[i];
                    var isLast = i == next.Floors.Length - 1;
                    if (FloorStructurallyChanged(old, f))
                        updates.Add(FloorWidget(f, next.NowMs, visitorId, isLast));
                }
            }

            patch += Patch.Widgets(updates);
        }

        if (previous is null || previous.FrameRev != next.FrameRev)
        {
            patch += DropHouseState.Changes(previous, next);
            patch += Patch.Signals(world is not null ? DropHouseFrame.From(world, next) : DropHouseFrame.From(next));
        }

        return patch;
    }

    private static bool HasRemovedOrReorderedFloors(TowerSnapshot prev, TowerSnapshot next)
    {
        if (next.Floors.Length < prev.Floors.Length) return true;
        for (var i = 0; i < prev.Floors.Length; i++)
        {
            if (prev.Floors[i].Id != next.Floors[i].Id) return true;
        }
        return false;
    }

    private static bool FloorStructurallyChanged(Floor a, Floor b)
    {
        if (a.OwnerId != b.OwnerId || a.OwnerLabel != b.OwnerLabel || a.JamStreak != b.JamStreak || a.Parts.Length != b.Parts.Length)
            return true;
        for (var i = 0; i < a.Parts.Length; i++)
        {
            var pa = a.Parts[i];
            var pb = b.Parts[i];
            if (pa.Id != pb.Id || pa.Kind != pb.Kind
                || Math.Round(pa.X, 1) != Math.Round(pb.X, 1)
                || Math.Round(pa.Y, 1) != Math.Round(pb.Y, 1)
                || Math.Round(pa.AngleDeg, 1) != Math.Round(pb.AngleDeg, 1)
                || pa.OwnerLabel != pb.OwnerLabel)
                return true;
        }
        return false;
    }

    [Route("POST /drophouse/floor/add", Group = "drophouse")]
    public sealed partial record ClaimFloor
    {
        public static Patch Handle(ClaimFloor route, DropHouseWorld world, HttpContext http)
        {
            var visitor = VisitorFrom(http);
            world.ClaimOrAddFloorLive(visitor, null);
            return Patch.None;
        }
    }

    [Route("POST /drophouse/floor/claim-jammed/{FloorId}", Group = "drophouse")]
    public sealed partial record ClaimJammed(int FloorId)
    {
        public static Patch Handle(ClaimJammed route, DropHouseWorld world, HttpContext http)
        {
            var visitor = VisitorFrom(http);
            world.TryClaimJammedFloor(route.FloorId, visitor, null);
            return Patch.None;
        }
    }

    [Route("POST /drophouse/part/add/{FloorId}/{Kind}", Group = "drophouse")]
    public sealed partial record AddPart(int FloorId, PartKind Kind)
    {
        public static Patch Handle(AddPart route, DropHouseWorld world, HttpContext http)
        {
            var visitor = VisitorFrom(http);
            var count = world.GetPartCount(route.FloorId);
            var offsetX = 82 + (count % 3) * 112;
            var offsetY = 178 + ((count / 3) % 2) * 44;
            var angle = route.Kind switch
            {
                PartKind.Ramp => (count % 2 == 0 ? 18 : -18),
                PartKind.Flipper => (count % 2 == 0 ? 12 : -12),
                PartKind.Fan => (count % 2 == 0 ? 0 : 180),
                PartKind.Conveyor => (count % 2 == 0 ? 12 : 168),
                _ => 0,
            };
            if (!world.TryAddPart(route.FloorId, visitor, route.Kind, offsetX, offsetY, angle, out var part) || part is null)
                return Patch.None;
            return Patch.Signals(SelectedFloor, route.FloorId) + Patch.Signals(SelectedPart, part.Id);
        }
    }

    [Route("POST /drophouse/part/move", Group = "drophouse")]
    public sealed partial record MovePart
    {
        public static Patch Handle(MovePart route, Signals signals, DropHouseWorld world, HttpContext http)
        {
            var drag = signals.Get<DropHouseDrag>();
            if (drag is null || drag.FloorId <= 0 || drag.PartId <= 0) return Patch.None;

            var visitor = VisitorFrom(http);
            world.TryMovePart(drag.FloorId, drag.PartId, visitor, drag.X, drag.Y, drag.Angle, drag.Commit);
            return Patch.None;
        }
    }

    [Route("POST /drophouse/part/rotate/{Delta}", Group = "drophouse")]
    public sealed partial record RotateSelected(int Delta)
    {
        public static Patch Handle(RotateSelected route, Signals signals, DropHouseWorld world, HttpContext http)
        {
            var floorId = signals.Get(SelectedFloor);
            var partId = signals.Get(SelectedPart);
            if (floorId <= 0 || partId <= 0) return Patch.None;
            var visitor = VisitorFrom(http);
            world.TryRotatePartBy(floorId, partId, visitor, route.Delta);
            return Patch.None;
        }
    }

    [Route("POST /drophouse/part/delete-selected", Group = "drophouse")]
    public sealed partial record DeleteSelected
    {
        public static Patch Handle(DeleteSelected route, Signals signals, DropHouseWorld world, HttpContext http)
        {
            var floorId = signals.Get(SelectedFloor);
            var partId = signals.Get(SelectedPart);
            if (floorId <= 0 || partId <= 0) return Patch.None;
            var visitor = VisitorFrom(http);
            world.TryDeletePart(floorId, partId, visitor);
            return Patch.Signals(SelectedFloor, 0) + Patch.Signals(SelectedPart, 0);
        }
    }

    [Route("POST /drophouse/part/poke/{FloorId}/{PartId}", Group = "drophouse")]
    public sealed partial record PokePart(int FloorId, int PartId)
    {
        public static Patch Handle(PokePart route, DropHouseWorld world, HttpContext http)
        {
            world.TryPokePart(route.FloorId, route.PartId);
            return Patch.None;
        }
    }

    [Route("POST /drophouse/handle", Group = "drophouse")]
    public sealed partial record SetHandle
    {
        public static Patch Handle(SetHandle route, Signals signals, DropHouseWorld world, HttpContext http)
        {
            var visitor = VisitorFrom(http);
            var draft = signals.Get(HandleDraft);
            world.SetHandleLive(visitor, draft);
            return Patch.Signals(HandleDraft, "");
        }
    }

    [Route("GET /drophouse/live", Group = "drophouse")]
    public sealed partial record Live
    {
        public static IResult Handle(Live route, DropHouseWorld world, HttpContext http)
        {
            var visitor = VisitorFrom(http);
            return Patch.Stream(request => Feed(world, visitor, request));
        }

        private static async IAsyncEnumerable<Patch> Feed(DropHouseWorld world, string visitor, StreamRequest request)
        {
            TowerSnapshot? previous = null;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(40));
            do
            {
                var next = world.Read();
                if (previous is not null && previous.StructuralRev == next.StructuralRev && previous.FrameRev == next.FrameRev)
                    continue;

                var patch = Reflect(previous, next, visitor, world);
                previous = next;
                if (patch != Patch.None)
                    yield return patch;
            } while (await timer.WaitForNextTickAsync(request.Aborted));
        }
    }
}
