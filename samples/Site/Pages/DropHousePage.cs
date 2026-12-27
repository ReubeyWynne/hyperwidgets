using DropHouse;
using Microsoft.AspNetCore.Http;
using static Site.Pages.DropHouseScene;

namespace Site.Pages;

public sealed partial record DropHousePage(SiteOrigin Origin, TowerSnapshot State, string VisitorId) : Page
{
    private const string VisitorCookie = "dh_visitor";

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
                        .Init(Listen(new Live(VisitorId), reopen: true)),
                ]).Styled(DropHouseLook.Column)),
            key: HouseId)
            .Styled(DropHouseLook.House)
            .Attr("data-dh-visitor", VisitorId)
            .Signals(Muted, false, ifMissing: true)
            .Signals(Following, false, ifMissing: true)
            .PersistedSignals(ActiveTheme, "scrapbook", "dh-theme")
            .Signals(HandleDraft, "", ifMissing: true)
            .Signals(SelectedFloor, 0, ifMissing: true)
            .Signals(SelectedPart, 0, ifMissing: true)
            .Signals(DropHouseFrame.From(State), ifMissing: true)
            .Signals(DragSignal, ifMissing: true)
            .Sfx(FrameSignal, Muted.Name)
            .SvgInterp(FrameSignal, Following.Name, ".dh-floor", "dhIndex", ".dh-m-slot", TowerConstants.FloorHeight)
            .SvgDrag(DragSignal, ".dh-part-owned", ".dh-rot-handle", "dh-selected", "dh-moved")
            .DropHouseFx(FrameSignal)
            .On(DropHouseEvent.PartSelected, e =>
            {
                SelectedFloor.Value = e.FloorId;
                SelectedPart.Value = e.PartId;
            })
            .On(DropHouseEvent.PartMoved, () => Call(new MovePart(VisitorId), SignalFilter.Only(DragSignal)))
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
            patch += Patch.Signals(world is not null ? DropHouseFrame.From(world, next) : DropHouseFrame.From(next));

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

    [Route("POST /drophouse/floor/add/{VisitorId}", Group = "drophouse")]
    public sealed partial record ClaimFloor(string VisitorId)
    {
        public static Patch Handle(ClaimFloor route, DropHouseWorld world)
        {
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var (_, _, after) = world.ClaimOrAddFloor(visitor, null);
            return Reflect(before, after, visitor, world);
        }
    }

    [Route("POST /drophouse/floor/claim-jammed/{FloorId}/{VisitorId}", Group = "drophouse")]
    public sealed partial record ClaimJammed(int FloorId, string VisitorId)
    {
        public static Patch Handle(ClaimJammed route, DropHouseWorld world)
        {
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var (_, after) = world.ClaimJammedFloor(route.FloorId, visitor, null);
            return Reflect(before, after, visitor, world);
        }
    }

    [Route("POST /drophouse/part/add/{FloorId}/{Kind}/{VisitorId}", Group = "drophouse")]
    public sealed partial record AddPart(int FloorId, PartKind Kind, string VisitorId)
    {
        public static Patch Handle(AddPart route, DropHouseWorld world)
        {
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var floor = before.Floors.FirstOrDefault(f => f.Id == route.FloorId);
            var count = floor?.Parts.Length ?? 0;
            var offsetX = 82 + (count % 3) * 112;
            var offsetY = 178 + ((count / 3) % 2) * 44;
            var angle = route.Kind switch
            {
                PartKind.Ramp => (count % 2 == 0 ? 18 : -18),
                PartKind.Flipper => (count % 2 == 0 ? 12 : -12),
                PartKind.Fan => (count % 2 == 0 ? 0 : 180),
                _ => 0,
            };
            var (part, after) = world.AddPart(route.FloorId, visitor, route.Kind, offsetX, offsetY, angle);
            var patch = Reflect(before, after, visitor, world);
            if (part is not null)
                patch += Patch.Signals(SelectedFloor, route.FloorId) + Patch.Signals(SelectedPart, part.Id);
            return patch;
        }
    }

    [Route("POST /drophouse/part/move/{VisitorId}", Group = "drophouse")]
    public sealed partial record MovePart(string VisitorId)
    {
        public static Patch Handle(MovePart route, Signals signals, DropHouseWorld world)
        {
            var drag = signals.Get<DropHouseDrag>();
            if (drag is null || drag.FloorId <= 0 || drag.PartId <= 0) return Patch.None;

            var visitor = NormalizeVisitor(route.VisitorId);
            if (!drag.Commit)
            {
                world.MovePart(drag.FloorId, drag.PartId, visitor, drag.X, drag.Y, drag.Angle, commit: false);
                return Patch.None;
            }
            var before = world.Read();
            var (_, after) = world.MovePart(drag.FloorId, drag.PartId, visitor, drag.X, drag.Y, drag.Angle, commit: true);
            return Reflect(before, after, visitor, world);
        }
    }

    [Route("POST /drophouse/part/rotate/{VisitorId}/{Delta}", Group = "drophouse")]
    public sealed partial record RotateSelected(string VisitorId, int Delta)
    {
        public static Patch Handle(RotateSelected route, Signals signals, DropHouseWorld world)
        {
            var floorId = signals.Get(SelectedFloor);
            var partId = signals.Get(SelectedPart);
            if (floorId <= 0 || partId <= 0) return Patch.None;
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var (_, after) = world.RotatePartBy(floorId, partId, visitor, route.Delta);
            return Reflect(before, after, visitor, world);
        }
    }

    [Route("POST /drophouse/part/delete-selected/{VisitorId}", Group = "drophouse")]
    public sealed partial record DeleteSelected(string VisitorId)
    {
        public static Patch Handle(DeleteSelected route, Signals signals, DropHouseWorld world)
        {
            var floorId = signals.Get(SelectedFloor);
            var partId = signals.Get(SelectedPart);
            if (floorId <= 0 || partId <= 0) return Patch.None;
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var (_, after) = world.DeletePart(floorId, partId, visitor);
            return Patch.Signals(SelectedFloor, 0) + Patch.Signals(SelectedPart, 0) + Reflect(before, after, visitor, world);
        }
    }

    [Route("POST /drophouse/part/poke/{FloorId}/{PartId}/{VisitorId}", Group = "drophouse")]
    public sealed partial record PokePart(int FloorId, int PartId, string VisitorId)
    {
        public static Patch Handle(PokePart route, DropHouseWorld world)
        {
            var visitor = NormalizeVisitor(route.VisitorId);
            var (_, after) = world.PokePart(route.FloorId, route.PartId, visitor);
            return Patch.Signals(DropHouseFrame.From(world, after));
        }
    }

    [Route("POST /drophouse/handle/{VisitorId}", Group = "drophouse")]
    public sealed partial record SetHandle(string VisitorId)
    {
        public static Patch Handle(SetHandle route, Signals signals, DropHouseWorld world)
        {
            var visitor = NormalizeVisitor(route.VisitorId);
            var before = world.Read();
            var draft = signals.Get(HandleDraft);
            var (_, after) = world.SetHandle(visitor, draft);
            return Patch.Signals(HandleDraft, "") + Reflect(before, after, visitor, world);
        }
    }

    [Route("GET /drophouse/live/{VisitorId}", Group = "drophouse")]
    public sealed partial record Live(string VisitorId)
    {
        public static IResult Handle(Live route, DropHouseWorld world) =>
            Patch.Stream(request => route.Feed(world, request));

        private async IAsyncEnumerable<Patch> Feed(DropHouseWorld world, StreamRequest request)
        {
            var visitor = NormalizeVisitor(VisitorId);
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
