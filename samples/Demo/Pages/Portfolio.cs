namespace Demo.Pages;

internal sealed record PortfolioOrigin(Uri Value)
{
    public string Url(string path) => new Uri(Value, path).AbsoluteUri;
}

internal sealed record PortfolioProject(string Slug, string Name, string Place, string Description, string Alt)
{
    public string File { get; } = $"/portfolio-art/{Slug}.jpg";
    public Portfolio.Project Route { get; } = new(Slug);

    private string SrcSet { get; } = $"/portfolio-art/{Slug}-720.jpg 720w, /portfolio-art/{Slug}.jpg 1440w";

    public ImageSource Image(string sizes) => new(File, 1440, 960, SrcSet, sizes);
}

internal static partial class Portfolio
{
    private static readonly PortfolioProject Coast = new("salt-and-stone", "Salt and Stone", "North Atlantic",
        "A study of the coastline where the tide meets dark rock.",
        "Foam breaks against dark headlands under a pale sun.");
    private static readonly PortfolioProject Ridge = new("above-the-clouds", "Above the Clouds", "Western Highlands",
        "The soft light and sharp edges of a high ridge just after sunrise.",
        "Layers of blue mountain ridges rise through the morning mist.");
    private static readonly PortfolioProject Dunes = new("the-quiet-dunes", "The Quiet Dunes", "Atlantic Dunes",
        "Long shadows trace the shapes that the wind leaves behind.",
        "Warm sand dunes overlap in long curves under a hazy sky.");

    private static readonly PortfolioProject[] Projects = [Coast, Ridge, Dunes];
    private static readonly (string Label, IRoute Route)[] Links = [("Work", new Show()), ("Contact", new Contact())];
    private const string FullWidth = "100vw";
    private const string GalleryWidth = "(min-width: 70rem) 22rem, (min-width: 56rem) 31vw, (min-width: 34rem) 47vw, 94vw";

    [Route("GET /portfolio", Group = "portfolio")]
    internal sealed partial record Show
    {
        public static Page Handle(Show route, PortfolioOrigin origin) => new IndexPage(origin);
    }

    [Route("GET /portfolio/work/{Slug}", Group = "portfolio")]
    internal sealed partial record Project(string Slug)
    {
        public static IResult Handle(Project route, PortfolioOrigin origin)
        {
            foreach (var project in Projects)
                if (project.Slug == route.Slug) return new ProjectPage(project, origin);
            return Results.NotFound();
        }
    }

    [Route("GET /portfolio/contact", Group = "portfolio")]
    internal sealed partial record Contact
    {
        public static Page Handle(Contact route, PortfolioOrigin origin) => new ContactPage(origin);
    }

    internal static Widget Layout(Widget body) => Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
        SiteHeader(Link(new Show(), Text("Fieldwork Studio"), navigation: LinkNavigation.Document).Class("field-brand"), Links),
        Main(body).Class("field-main"),
        SiteFooter(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Sm, children: [
            Text("Fieldwork Studio").Class("field-brand"),
            Link(new Contact(), Text("Contact"), navigation: LinkNavigation.Document),
        ])),
    ]).Class("field-site");

    private static Widget CaptionedProject(PortfolioProject project) => Link(project.Route,
        Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Space.Sm, children: [
            Image(project.Image(GalleryWidth), "", ImageLoading.Lazy),
            Heading(HeadingLevel.H3, project.Name).Class("field-card-title"),
            Text(project.Place).Class("field-label"),
        ]), navigation: LinkNavigation.Document).Class("field-card");

    private static Widget Intro(string title, string text) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Md, children: [
            Heading(HeadingLevel.H1, title).Class("field-title"),
            Text(text).Class("field-copy"),
        ]);

    private static PageMetadata PageHead(PortfolioOrigin origin, IRoute route, string description, PortfolioProject image) =>
        new(description, origin.Url(route.Url), origin.Url(image.File));

    private sealed record IndexPage(PortfolioOrigin Origin) : Page
    {
        private const string Description = "Coastal and highland photographs, from the North Atlantic to the western ridges.";
        public override string Title => "Fieldwork Studio";
        public override PageMetadata Metadata => PageHead(Origin, new Show(), Description, Coast);

        protected override Widget Scaffold() => Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            SiteSection(SiteHero(
                Intro("Landscape photography", Description),
                Picture(Coast.Image(FullWidth), "", [
                    new PictureSource("/portfolio-art/salt-and-stone-portrait.svg", Media: "(max-width: 40rem)", Width: 720, Height: 960),
                ], fetchPriority: FetchPriority.High),
                overlay: true), fullBleed: true),
            SiteSection(Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: Space.Lg, children: [
                Heading(HeadingLevel.H2, "Selected work").Class("field-section-title"),
                SiteGallery(Array.ConvertAll(Projects, CaptionedProject)),
            ])),
        ]);
    }

    private sealed record ProjectPage(PortfolioProject Work, PortfolioOrigin Origin) : Page
    {
        public override string Title => $"{Work.Name} | Fieldwork Studio";
        public override PageMetadata Metadata => PageHead(Origin, Work.Route, Work.Description, Work);

        protected override Widget Scaffold() => Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: [
            SiteSection(SiteHero(Intro(Work.Name, $"{Work.Place}. {Work.Description}"),
                Image(Work.Image("(min-width: 70rem) 35rem, (min-width: 56rem) 48vw, 94vw"), Work.Alt, fetchPriority: FetchPriority.High))),
            SiteSection(Link(new Show(), Text("Back to selected work"), navigation: LinkNavigation.Document).Class("field-action")),
        ]).Class("field-detail");
    }

    private sealed record ContactPage(PortfolioOrigin Origin) : Page
    {
        private const string Description = "Get in touch about editorial work, print enquiries and commissions.";
        public override string Title => "Contact | Fieldwork Studio";
        public override PageMetadata Metadata => PageHead(Origin, new Contact(), Description, Ridge);

        protected override Widget Scaffold() => SiteSection(Column(crossAxisAlignment: CrossAxisAlignment.Start, spacing: Space.Lg, children: [
            Intro("Contact", Description),
            Link("mailto:studio@example.com", Text("studio@example.com"), navigation: LinkNavigation.Document).Class("field-action"),
        ]));
    }
}
