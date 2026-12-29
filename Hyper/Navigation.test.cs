using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Request expressions keep their URL inside one string, and link clicks keep the browser's own behaviour.</summary>
public sealed class NavigationTests
{
    [Fact]
    public void ARequestUrlStaysInsideItsString()
    {
        var code = Get("/a'b\"c\n@post('/x') $count `t` </script>").Code;

        Assert.Equal("@get(\"/a\\u0027b\\\"c\\n\\u0040post(\\u0027/x\\u0027) \\u0024count \\u0060t\\u0060 \\u003c/script\\u003e\", {filterSignals: {include: /(?!)/}})", code);
        Assert.DoesNotContain("@post", code);
        Assert.DoesNotContain("$count", code);
    }

    [Fact]
    public void AStreamClosesWhenItsElementLeavesThePage()
    {
        Assert.Equal("@get(\"/imports/3/progress\", {requestCancellation: 'cleanup'})", Listen("/imports/3/progress").Code);
    }

    [Fact]
    public void ALinkClickWithAModifierKeyIsLeftToTheBrowser()
    {
        var code = Navigate().Code;

        Assert.Contains("!evt.defaultPrevented", code);
        Assert.Contains("evt.button === 0", code);
        Assert.Contains("!evt.metaKey && !evt.ctrlKey && !evt.shiftKey && !evt.altKey", code);
        Assert.Contains("!a.hasAttribute('download')", code);
        Assert.Contains("!u.href.includes('#')", code);
        Assert.Contains("u.origin === location.origin", code);
        Assert.Contains("u.protocol === 'http:' || u.protocol === 'https:'", code);
        Assert.EndsWith("{ evt.preventDefault(); @get(u.href, {filterSignals: {include: /(?!)/}}) }", code);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("", false)]
    public void DatastarRequestPredicateUsesTheProtocolValue(string? header, bool expected)
    {
        var http = new DefaultHttpContext();
        if (header is not null) http.Request.Headers["Datastar-Request"] = header;
        Assert.Equal(expected, http.IsDatastarRequest());
    }

    [Theory]
    [InlineData("/todos", "", "/todos")]
    [InlineData("/todos", "?page=2&filter=open", "/todos?page=2&filter=open")]
    [InlineData("/todos", "?datastar=%7B%7D", "/todos")]
    [InlineData("/todos", "?page=2&datastar=%7B%7D&filter=open", "/todos?page=2&filter=open")]
    [InlineData("", "?q=1", "/?q=1")]
    public void ThePageUrlKeepsTheQueryWithoutTheSignals(string path, string query, string expected)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(query.Length == 0 ? null : query);

        Assert.Equal(expected, PageRenderer.PageUrl(http.Request));
    }

    [Fact]
    public void ThePageUrlIncludesThePathBase()
    {
        var http = new DefaultHttpContext();
        http.Request.PathBase = "/app";
        http.Request.Path = "/todos";
        http.Request.QueryString = new QueryString("?page=2");

        Assert.Equal("/app/todos?page=2", PageRenderer.PageUrl(http.Request));
    }

    [Fact]
    public void ARequestUrlEscapesEveryCharacterAsTheTranslatorDoes()
    {
        var all = new string([.. Enumerable.Range(0, 0x3000).Select(i => (char)i)]);
        Assert.Equal(TranslatorJsString(all), ClientJson.String(all));
        Assert.Equal("\"/plain/path\"", ClientJson.String("/plain/path"));
        Assert.Equal("\"\"", ClientJson.String(""));
    }

    /// <summary>A copy of the generator's <c>ClientTranslator.JsString</c>, which is internal to the generator.</summary>
    private static string TranslatorJsString(string value)
    {
        var sb = new System.Text.StringBuilder("\"");
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '@' or '$' or '`' or '<' or '>' or '&' or '\'':
                case < ' ':
                case '\u2028' or '\u2029':
                    sb.Append("\\u").Append(((int)c).ToString("x4")); break;
                default: sb.Append(c); break;
            }
        }
        return sb.Append('"').ToString();
    }
}
