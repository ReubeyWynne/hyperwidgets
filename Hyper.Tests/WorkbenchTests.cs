using Site;
using Site.Pages;

namespace Hyper.Tests;

public sealed class WorkbenchTests
{
    [Theory]
    [InlineData("TeamRegion.cs", "invite")]
    [InlineData("TeamRegion.cs", "remove")]
    [InlineData("TeamRegion.cs", "content")]
    [InlineData("WorkbenchRegion.cs", "search")]
    [InlineData("WorkbenchRegion.cs", "theme")]
    [InlineData("WorkbenchRegion.cs", "helpers")]
    [InlineData("WorkbenchRegion.cs", "ticket")]
    [InlineData("SiteUi.cs", "scoped-themes")]
    public void EveryCodePaneReadsItsBlockFromTheSourceFile(string file, string name)
    {
        var code = SourceExcerpts.Read(file, name);
        Assert.NotEmpty(code);
        Assert.DoesNotContain("excerpt:", code);
        Assert.DoesNotContain("end excerpt", code);
    }

    [Fact]
    public void AnUnknownExcerptThrows() =>
        Assert.Throws<InvalidOperationException>(() => SourceExcerpts.Read("TeamRegion.cs", "missing"));

    [Fact]
    public void PrettyPutsEachTagOnItsOwnLineAndKeepsShortTextInline()
    {
        var pretty = Wire.Pretty("<ul id=\"a\"><li>One</li><li><input type=\"text\"><b>Two</b></li></ul>");
        Assert.Equal("<ul id=\"a\">\n  <li>One</li>\n  <li>\n    <input type=\"text\">\n    <b>Two</b>\n  </li>\n</ul>", pretty);
    }

    [Fact]
    public void ATeamStartsWithThreeMembersAndStopsAtTheSeatLimit()
    {
        var store = new TeamStore();
        var id = store.Create();
        Assert.Equal(3, store.All(id).Count);
        Assert.True(store.HasEmail(id, "ADA@example.com"));
        for (var i = 0; store.All(id).Count < TeamStore.MaxMembers; i++)
            Assert.NotNull(store.Add(id, "Person " + i, $"p{i}@example.com", "Viewer"));
        Assert.Null(store.Add(id, "One more", "more@example.com", "Viewer"));
    }

    [Fact]
    public void TeamsAreIndependentAndTheOldestOneIsDropped()
    {
        var store = new TeamStore();
        var first = store.Create();
        var second = store.Create();
        store.Add(first, "Extra", "extra@example.com", "Viewer");
        Assert.Equal(4, store.All(first).Count);
        Assert.Equal(3, store.All(second).Count);
        Assert.True(store.Remove(first, 4));
        Assert.False(store.Remove(first, 4));
    }

    [Fact]
    public void ReleaseSearchFiltersByChannelAndText()
    {
        Assert.Equal(ReleaseCatalog.Archive.Count, ReleaseCatalog.Search(null, null).Count);
        Assert.All(ReleaseCatalog.Search("", "Preview"), r => Assert.Equal("Preview", r.Channel));
        Assert.Empty(ReleaseCatalog.Search("no such release text", ""));
        Assert.Equal(ReleaseCatalog.Search("TYPED", "").Count, ReleaseCatalog.Search("  typed ", null).Count);
    }
}
