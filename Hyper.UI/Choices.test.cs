using Hyper.UI;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;
using static Hyper.Tests.KitRendering;

namespace Hyper.Tests;

public sealed class ChoicesTests
{
    [Fact]
    public void NamedChoicesRenderDefaultsWithoutBindingSignals()
    {
        Choice<int>[] choices = [new(3, "Editor"), new(7, "Reviewer"), new(9, "Owner") { Disabled = true }];
        var html = Html(Kit.ChoiceSelect("role", choices, selected: choices[1], required: true));

        Assert.Contains("name=\"role\"", html);
        Assert.Contains("value=\"7\" selected", html);
        Assert.Contains("value=\"9\" disabled", html);
        Assert.DoesNotContain("data-bind", html);
    }

    [Fact]
    public void DisabledSelectionFallsBackToTheRequiredPrompt()
    {
        Choice<int> unavailableChoice = new(9, "Owner") { Disabled = true };
        var unavailable = Html(Kit.ChoiceSelect("role", [unavailableChoice], selected: unavailableChoice, required: true));
        Assert.Contains("value=\"\" selected", unavailable);
        Assert.Contains("Choose an option", unavailable);
    }

    [Fact]
    public void DisabledNamedMultipleChoiceOmitsThePresenceMarker()
    {
        Choice<int>[] choices = [new(3, "Editor")];
        var html = Html(Kit.SearchChoiceMany("roles", choices, selected: [3], disabled: true));

        Assert.Contains("name=\"roles\" disabled", html);
        Assert.Contains("value=\"3\" selected", html);
        Assert.DoesNotContain("roles.__present", html);
        Assert.DoesNotContain("data-bind", html);
    }

    [Fact]
    public void UseComboboxRegistersClientScript()
    {
        var services = new ServiceCollection();
        services.AddHyper(options => options.UseHyperUI().UseCombobox());
        using var provider = services.BuildServiceProvider();
        Assert.Contains("data-combobox", provider.Options().ClientScriptAsset.Text);
    }

    [Fact]
    public void ChoiceSelectAllowsDuplicateLabelsAndRejectsDuplicateOrUnsupportedIds()
    {
        var bind = new Signal<string>("reviewer");
        var choices = new Choice<string>[]
        {
            new("usr-17", "Alex Smith") { Description = "Platform" },
            new("usr-42", "Alex Smith") { Description = "Design" },
            new("usr-99", "Legacy Bot") { Disabled = true },
        };

        var html = Html(Kit.ChoiceSelect(bind, choices, "reviewer", label: "Reviewer", required: true, invalid: true, key: "rev-sel"));
        Assert.Contains("data-hw=\"choice-select\"", html);
        Assert.Contains("<select", html);
        Assert.Contains("name=\"reviewer\"", html);
        Assert.Contains("aria-label=\"Reviewer\"", html);
        Assert.Contains("aria-invalid=\"true\"", html);
        Assert.Contains("value=\"usr-17\"", html);
        Assert.Contains("value=\"usr-42\"", html);
        Assert.Contains("Platform", html);
        Assert.Contains("Design", html);
        Assert.Contains("value=\"usr-99\" disabled", html);

        var dup = new Choice<string>[] { new("same", "One"), new("same", "Two") };
        Assert.Throws<ArgumentException>(() => Kit.ChoiceSelect(bind, dup, "reviewer"));
        Assert.Throws<NotSupportedException>(() => Kit.ChoiceSelect(new Signal<DateOnly>("d"), [new(new DateOnly(2024, 1, 1), "Day")], "d"));
    }

    [Fact]
    public void SearchChoiceRendersComboboxMarkupWithDistinctOptionIds()
    {
        var bind = new Signal<string>("reviewer");
        var choices = new Choice<string>[]
        {
            new("usr-17", "Alex Smith") { Description = "Platform" },
            new("usr-42", "Alex Smith") { Description = "Design" },
            new("usr-99", "Legacy Bot") { Disabled = true },
        };

        var html = Html(Kit.SearchChoice(bind, choices[1], "reviewer", choices,
            label: "Reviewer", placeholder: "Search reviewers...", key: "rev-box"));

        Assert.Contains("id=\"rev-box\"", html);
        Assert.Contains("data-hw=\"combobox\"", html);
        Assert.Contains("data-combobox", html);
        Assert.Contains("data-selected-value=\"usr-42\"", html);
        Assert.Contains("data-selected-label=\"Alex Smith\"", html);
        Assert.Contains("type=\"hidden\"", html);
        Assert.Contains("name=\"reviewer\"", html);
        Assert.Contains("value=\"usr-42\"", html);
        Assert.Contains("data-bind:reviewer", html);
        Assert.Contains("data-combobox-value", html);
        Assert.Contains("data-hw-part=\"combobox-input\"", html);
        Assert.Contains("role=\"combobox\"", html);
        Assert.Contains("aria-autocomplete=\"list\"", html);
        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Contains("aria-controls=\"rev-box-list\"", html);
        Assert.Contains("data-hw-part=\"combobox-list\"", html);
        Assert.Contains("data-hw-part=\"combobox-option\"", html);
        Assert.Contains("aria-disabled=\"true\"", html);
        Assert.Contains("data-choice-value=\"usr-17\"", html);
        Assert.Contains("data-choice-value=\"usr-42\"", html);

        var id17 = ChoiceFormat.SafeOptionId("rev-box", "usr-17");
        var id42 = ChoiceFormat.SafeOptionId("rev-box", "usr-42");
        Assert.NotEqual(id17, id42);
        Assert.Contains($"id=\"{id17}\"", html);
        Assert.Contains($"id=\"{id42}\"", html);

        var dup = new Choice<string>[] { new("same", "One"), new("same", "Two") };
        Assert.Throws<ArgumentException>(() => Kit.SearchChoice(bind, null, "reviewer", dup));
        Assert.NotEqual(
            ChoiceFormat.SafeOptionId("c", "a b"),
            ChoiceFormat.SafeOptionId("c", "a-b"));
    }

    [Fact]
    public void RemoteSearchChoiceRendersLookupAttributesAndRejectsInvalidArguments()
    {
        var bind = new Signal<string>("reviewer");
        Func<ChoiceQuery, IRoute> lookup = q =>
        {
            var url = $"/choices?text={Uri.EscapeDataString(q.Text)}&limit={q.Limit}";
            if (q.Cursor is not null) url += $"&cursor={Uri.EscapeDataString(q.Cursor)}";
            return new StubRoute("GET", url);
        };

        var html = Html(Kit.SearchChoice(bind, new Choice<string>("usr-42", "Alex Smith"), "reviewer", lookup,
            label: "Reviewer", placeholder: "Search...", emptyText: "Nothing found.", limit: 12, debounceMs: 120, key: "remote-box"));

        Assert.Contains("id=\"remote-box\"", html);
        Assert.Contains("data-combobox-mode=\"remote\"", html);
        Assert.Contains("data-combobox-method=\"GET\"", html);
        Assert.Contains("data-combobox-url=\"/choices?text=__hw_choice_text__&amp;limit=12\"", html);
        Assert.Contains("data-combobox-cursor-url=\"/choices?text=__hw_choice_text__&amp;limit=12&amp;cursor=__hw_choice_cursor__\"", html);
        Assert.Contains("data-combobox-debounce=\"120\"", html);
        Assert.Contains("data-combobox-empty-text=\"Nothing found.\"", html);
        Assert.Contains("data-selected-value=\"usr-42\"", html);
        Assert.Contains("data-selected-label=\"Alex Smith\"", html);

        Assert.Throws<ArgumentException>(() => Kit.SearchChoice(bind, null, "reviewer", _ => new StubRoute("POST", "/choices")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.SearchChoice(bind, null, "reviewer", lookup, limit: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.SearchChoice(bind, null, "reviewer", lookup, debounceMs: -1));
        Assert.Throws<NotSupportedException>(() => Kit.SearchChoice(new Signal<DateOnly>("d"), null, "d", lookup));
    }

    [Fact]
    public void SearchChoiceOptionsEchoesQueryCursorKeyedOptionsAndEmptyState()
    {
        var page = new ChoicePage<string>(
            [
                new("usr-17", "Alex Smith") { Description = "Platform" },
                new("usr-42", "Alex Smith") { Description = "Design" },
                new("usr-99", "Legacy Bot") { Disabled = true },
            ],
            NextCursor: "cur:4");

        var html = Html(Kit.SearchChoiceOptions("remote-box", page, queryText: "Smith", selectedId: "usr-42"));
        Assert.Contains("data-combobox-results", html);
        Assert.Contains("data-choice-query=\"Smith\"", html);
        Assert.Contains("data-choice-next-cursor=\"cur:4\"", html);
        Assert.Contains($"id=\"{ChoiceFormat.SafeOptionId("remote-box", "usr-17")}\"", html);
        Assert.Contains($"id=\"{ChoiceFormat.SafeOptionId("remote-box", "usr-42")}\"", html);
        Assert.Contains("data-choice-value=\"usr-42\"", html);
        Assert.Contains("aria-selected=\"true\"", html);
        Assert.Contains("aria-disabled=\"true\"", html);

        var emptyHtml = Html(Kit.SearchChoiceOptions("remote-box", new ChoicePage<string>([]), queryText: "zzz", emptyText: "No matches."));
        Assert.Contains("data-choice-query=\"zzz\"", emptyHtml);
        Assert.Contains("data-combobox-empty", emptyHtml);
        Assert.Contains("No matches.", emptyHtml);

        Assert.Throws<ArgumentException>(() => Kit.SearchChoiceOptions("remote-box", new ChoicePage<string>([new("dup", "A"), new("dup", "B")])));
    }

    [Fact]
    public void NativeMultipleChoiceRendersAnEnabledPresenceMarkerAndSelectionLimit()
    {
        var bind = new Signal<string[]>("team");
        var choices = new Choice<string>[]
        {
            new("usr-17", "Alex Smith") { Description = "Platform" },
            new("usr-42", "Alex Smith") { Description = "Design" },
        };

        var nativeHtml = Html(Kit.ChoiceSelectMany(bind, choices, "team", max: 2, label: "Team", required: true, invalid: true, key: "team-sel"));
        Assert.Contains("data-hw=\"choice-select-many\"", nativeHtml);
        Assert.Contains("data-hw-part=\"choice-select-many-select\"", nativeHtml);
        Assert.Contains("multiple", nativeHtml);
        Assert.Contains("data-choice-max=\"2\"", nativeHtml);
        Assert.Contains($"name=\"{new FieldPath("team").PresenceMarkerName}\"", nativeHtml);
        Assert.Contains("value=\"usr-17\"", nativeHtml);
        Assert.Contains("value=\"usr-42\"", nativeHtml);
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.ChoiceSelectMany(bind, choices, "team", max: 0));
        Assert.Throws<NotSupportedException>(() => Kit.ChoiceSelectMany(new Signal<DateOnly[]>("d"), [new(new DateOnly(2024, 1, 1), "Day")], "d"));
    }

    [Fact]
    public void LocalMultipleSearchRendersRepeatedValuesAndRemovableChips()
    {
        Choice<string>[] selected = [
            new("usr-17", "Alex Smith") { Description = "Platform" },
            new("usr-42", "Alex Smith") { Description = "Design" },
        ];
        var localHtml = Html(Kit.SearchChoiceMany(new Signal<string[]>("team"), selected, "team", selected,
            max: 3, placeholder: "Add...", key: "team-box"));
        Assert.Contains("data-combobox-multiple=\"true\"", localHtml);
        Assert.Contains("aria-multiselectable=\"true\"", localHtml);
        Assert.Contains("data-combobox-max=\"3\"", localHtml);
        Assert.Contains($"name=\"{new FieldPath("team").PresenceMarkerName}\"", localHtml);
        Assert.Contains("name=\"team\" value=\"usr-17\"", localHtml);
        Assert.Contains("name=\"team\" value=\"usr-42\"", localHtml);
        Assert.Contains("aria-label=\"Remove Alex Smith (Platform)\"", localHtml);
        Assert.Contains("aria-label=\"Remove Alex Smith (Design)\"", localHtml);
        Assert.DoesNotContain("data-combobox-input\" name=", localHtml);
    }

    [Fact]
    public void RemoteMultipleSearchRendersSelectionsAndOmitsAnUnusedCursor()
    {
        var bind = new Signal<string[]>("team");
        Choice<string>[] selected = [new("usr-17", "Alex Smith") { Description = "Platform" }];
        var remoteHtml = Html(Kit.SearchChoiceMany(bind, selected, "team",
            q => new StubRoute("GET", $"/choices?text={Uri.EscapeDataString(q.Text)}"), max: 2, key: "team-remote"));
        Assert.Contains("data-combobox-mode=\"remote\"", remoteHtml);
        Assert.Contains("data-combobox-multiple=\"true\"", remoteHtml);
        Assert.DoesNotContain("data-combobox-cursor-url", remoteHtml);
        Assert.Contains("aria-label=\"Remove Alex Smith (Platform)\"", remoteHtml);
        Assert.Throws<ArgumentException>(() => Kit.SearchChoiceMany(bind, [], "team", _ => new StubRoute("POST", "/choices")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.SearchChoiceMany(bind, [], "team", selected, max: 0));
    }

    private sealed record StubRoute(string Method, string Url) : IRoute;
}
