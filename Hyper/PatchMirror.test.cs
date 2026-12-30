using Hyper.Testing;
using Hyper.UI;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class PatchMirrorTests
{
    private sealed record Lamp(bool On, int Pulls) : Hyper.Page
    {
        public override string Title => "Lamp";

        protected override Widget Scaffold() => Column(children: [State(On), Count(Pulls)]);

        public static Widget State(bool on) => Text(on ? "On" : "Off", key: "state");

        public static Widget Count(int pulls) => Text($"{pulls} pulls", key: "count");
    }

    private static readonly IServiceProvider Services = new ServiceCollection().AddHyper().BuildServiceProvider();

    [Fact]
    public async Task ACompletePatchMatchesAFreshRender()
    {
        var (on, pulls) = (false, 0);
        var mirror = await PatchMirror.Open(Services, () => new Lamp(on, pulls));
        (on, pulls) = (true, 1);

        var cost = await mirror.Apply(Patch.Widgets(Lamp.State(on), Lamp.Count(pulls)));

        Assert.Equal(2, cost.Events);
        await mirror.AssertMatchesFreshRender();
    }

    private sealed record CssPanel(string Caption) : Widget
    {
        public override Key? Key => "css-panel";

        protected internal override void RenderCore(RenderContext ctx)
        {
            var panel = ctx.Element("section", Key).Style("height", "8rem");
            panel.Open();
            RenderChild(Scroll(Text(Caption)).Class("css-scroll"), ctx.Child());
            panel.Close();
        }
    }

    private sealed record CssPanelPage(string Caption) : Page
    {
        public override string Title => "CSS panel";
        protected override Widget Scaffold() => Column(children: [new CssPanel(Caption)]);
    }

    [Fact]
    public async Task CssSizedCustomWidgetPatchMatchesAFreshRender()
    {
        var caption = "Before";
        var mirror = await PatchMirror.Open(Services, () => new CssPanelPage(caption));
        caption = "After";

        await mirror.Apply(Patch.Widgets(new CssPanel(caption)));
        await mirror.AssertMatchesFreshRender();
    }

    private static readonly ThemeValues Vault = ThemeValues.Named("patch-vault").With(Colors.Surface, "#eeeeee", "#222222");

    private sealed record VaultPage(string Caption) : Page
    {
        public override string Title => "Vault patch";
        protected override Widget Scaffold() => Column(children: [CardRoot(Caption)]);
        internal static Widget CardRoot(string caption) =>
            ThemeScope(Vault, new VaultCard(caption));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScopedCardAndIndependentDescendantPatchesMatchFreshRender(bool templates)
    {
        using var services = new ServiceCollection().AddHyper(options =>
        {
            options.CompiledTemplates = templates;
            options.VerifyTemplates = templates;
            options.UseHyperUI(ThemeData.Default.Include(KitStyles.Contract));
            options.AddThemeValues(Vault);
        }).BuildServiceProvider();
        var caption = "Before";
        var mirror = await PatchMirror.Open(services, () => new VaultPage(caption));
        if (templates) Assert.True(TemplateEngine.For(typeof(VaultCard)).Usable > 0);

        caption = "Updated root";
        Assert.Equal(1, (await mirror.Apply(Patch.Widgets(VaultPage.CardRoot(caption)))).Events);
        await mirror.AssertMatchesFreshRender();

        caption = "Updated descendant";
        Assert.Equal(1, (await mirror.Apply(Patch.Widgets(new VaultCaption(caption)))).Events);
        await mirror.AssertMatchesFreshRender();
    }

    [Fact]
    public async Task AForgottenWidgetFails()
    {
        var (on, pulls) = (false, 0);
        var mirror = await PatchMirror.Open(Services, () => new Lamp(on, pulls));
        (on, pulls) = (true, 1);

        await mirror.Apply(Patch.Widgets(Lamp.State(on)));

        await Assert.ThrowsAsync<PatchMismatchException>(mirror.AssertMatchesFreshRender);
    }
}


internal sealed partial record VaultCaption(string Caption) : Component
{
    public override Key? Key => "vault-caption";
    protected override Widget Build() => Text(Caption, style: new TextStyle(Color: CoreTokens.Ink));
}


internal sealed partial record VaultCard(string Caption) : Component
{
    public override Key? Key => "scoped-card";
    protected override Widget Build() => Kit.Card(new VaultCaption(Caption));
}
