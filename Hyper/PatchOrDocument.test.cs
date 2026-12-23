using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>A handler names one patch and one document, and the request decides which of them it gets.</summary>
public sealed class PatchOrDocumentTests
{
    private static readonly Patch Row = Patch.Widgets(Text("Patched row", key: "row"));

    private sealed record Orders(Action? OnBuild = null) : Page
    {
        public override string Title => "Orders";
        public override int StatusCode => StatusCodes.Status422UnprocessableEntity;

        protected override Widget Scaffold()
        {
            OnBuild?.Invoke();
            return Text("Full page");
        }
    }

    private sealed record Report : Page
    {
        public override string Title => "Report";
        protected override Widget Scaffold() =>
            Deferred("figures", async _ => { await Task.Yield(); return Text("Figures"); }, placeholder: Text("Loading"));
    }

    private sealed record StreamedReport : Page
    {
        public override string Title => "Report";
        public override bool? StreamSections => true;
        protected override Widget Scaffold() =>
            Deferred("figures", async _ => { await Task.Yield(); return Text("Figures"); }, placeholder: Text("Loading"));
    }

    private sealed record ShowOrders : IRoute
    {
        public string Method => "GET";
        public string Url => "/orders?page=2";
    }

    private sealed record Counted(Action OnBuild) : Component
    {
        public override Key? Key => "counted";
        protected override Widget Build()
        {
            OnBuild();
            return Text("Counted");
        }
    }

    private static async Task<(DefaultHttpContext Http, string Body)> Run(IResult result, bool datastar, string method = "GET", IServiceProvider? services = null)
    {
        var http = Hosts.Context(Hosts.Templates);
        if (services is not null) http.RequestServices = services;
        http.Request.Method = method;
        http.Request.Path = "/orders";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        http.Response.Body = new MemoryStream();
        await result.ExecuteAsync(http);
        http.Response.Body.Position = 0;
        return (http, await new StreamReader(http.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ADatastarRequestGetsOnlyThePatch()
    {
        var (http, body) = await Run(Row.WithDocument(new Orders()), datastar: true);
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Equal("text/event-stream", http.Response.ContentType);
        Assert.Contains("Patched row", body);
        Assert.DoesNotContain("Full page", body);
    }

    [Fact]
    public async Task APlainRequestGetsThePageWithItsStatusCode()
    {
        var (http, body) = await Run(Row.WithDocument(new Orders()), datastar: false);
        Assert.Equal(422, http.Response.StatusCode);
        Assert.StartsWith("text/html", http.Response.ContentType);
        Assert.Contains("Full page", body);
        Assert.DoesNotContain("Patched row", body);
    }

    [Fact]
    public async Task APlainPostIsLedToTheRoute()
    {
        var (http, body) = await Run(Row.WithDocument(new ShowOrders()), datastar: false, method: "POST");
        Assert.Equal(303, http.Response.StatusCode);
        Assert.Equal("/orders?page=2", http.Response.Headers.Location.ToString());
        Assert.Equal("", body);
    }

    [Fact]
    public async Task ADatastarPostStaysOnThePage()
    {
        var (http, body) = await Run(Row.WithDocument(new ShowOrders()), datastar: true, method: "POST");
        Assert.Equal(200, http.Response.StatusCode);
        Assert.Contains("Patched row", body);
        Assert.DoesNotContain("location.assign", body);
    }

    [Fact]
    public async Task TheAnswerThatIsNotSentNeverRenders()
    {
        var pages = 0;
        var widgets = 0;
        var result = Patch.Widgets(new Counted(() => widgets++)).WithDocument(new Orders(() => pages++));

        await Run(result, datastar: true);
        Assert.Equal(0, pages);
        Assert.NotEqual(0, widgets);

        widgets = 0;
        await Run(result, datastar: false);
        Assert.NotEqual(0, pages);
        Assert.Equal(0, widgets);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CachesKeepTheTwoAnswersApart(bool datastar)
    {
        var (http, _) = await Run(Row.WithDocument(new Orders()), datastar);
        Assert.Contains("Datastar-Request", http.Response.Headers.Vary.ToString());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task APageThatAnswersAPlainWriteArrivesComplete(string method)
    {
        var (_, body) = await Run(Row.WithDocument(new Report()), datastar: false, method);
        Assert.Contains("Figures", body);
        Assert.DoesNotContain("<template for=", body);
        Assert.DoesNotContain("Loading", body);
    }

    [Fact]
    public async Task APageThatAnswersAPlainGetStillStreams()
    {
        var (_, body) = await Run(Row.WithDocument(new Report()), datastar: false);
        Assert.Contains("<template for=\"figures\">", body);
    }

    [Fact]
    public async Task APageCanStillChooseToStreamAfterAWrite()
    {
        var (_, body) = await Run(new StreamedReport(), datastar: false, method: "POST");
        Assert.Contains("<template for=\"figures\">", body);
    }

    [Fact]
    public void ATestReadsBothAnswers()
    {
        var page = new Orders();
        var result = Row.WithDocument(page);
        Assert.Same(Row, result.Patch);
        Assert.Same(page, result.Document);
    }

    [Theory]
    [InlineData("Development", false, false, 1)]
    [InlineData("Development", true, false, 0)]
    [InlineData("Development", false, true, 0)]
    [InlineData("Production", false, false, 0)]
    public async Task DevelopmentWarnsWhenAPlainRequestGetsEvents(string environment, bool datastar, bool withDocument, int warnings)
    {
        var logs = new Logs();
        await using var services = new ServiceCollection()
            .AddLogging(b => b.ClearProviders().AddProvider(logs))
            .AddSingleton<IHostEnvironment>(new Host(environment))
            .AddHyper()
            .BuildServiceProvider();

        await Run(withDocument ? Row.WithDocument(new Orders()) : Row, datastar, services: services);

        Assert.Equal(warnings, logs.Warnings.Count);
        Assert.All(logs.Warnings, w => Assert.Contains("GET /orders", w));
    }

    private sealed class Host(string environment) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environment;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Logs : ILoggerProvider, ILogger
    {
        public List<string> Warnings { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Warnings.Add(formatter(state, exception));
        }
    }
}
