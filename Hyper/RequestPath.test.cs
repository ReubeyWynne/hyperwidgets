using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class RequestPathTests
{
    [Fact]
    public void ExternalButtonIsEnabledWithoutInlineAction()
    {
        var http = Hosts.Context(Hosts.Templates);
        var result = PageRenderer.Render(RawButton(Text("Copy"), enabled: true).Attr("data-copy", "hello"), http);
        try
        {
            var html = Encoding.UTF8.GetString(result.Out.Written);
            Assert.Contains("data-copy=\"hello\"", html);
            Assert.DoesNotContain("disabled", html);
            Assert.DoesNotContain("data-on:click", html);
        }
        finally { result.Out.Dispose(); }
    }

    private sealed partial record PathLabel : Component
    {
        protected override Widget Build() => PagePath(path => Text(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PagePathUsesCurrentRequestAndActionReferer(bool templates)
    {
        var tree = new PathLabel();
        string Render(string path, bool post = false)
        {
            var http = Hosts.Context(Hosts.For(templates));
            http.Request.Path = path;
            if (post) { http.Request.Method = "POST"; http.Request.Headers.Referer = "https://example.test/original"; }
            var result = PageRenderer.Render(tree, http);
            try { return Encoding.UTF8.GetString(result.Out.Written); }
            finally { result.Out.Dispose(); }
        }
        Assert.Contains("/first", Render("/first"));
        Assert.Contains("/second", Render("/second"));
        Assert.Contains("/original", Render("/action", true));
    }
}
