using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>A Datastar expression, such as <c>@post('/todos')</c> or <c>$count + 1</c>.</summary>
public readonly record struct Expr(string Code)
{
    /// <summary>Runs one expression after the other.</summary>
    public static Expr operator +(Expr first, Expr second) => new($"{first.Code}; {second.Code}");

    public override string ToString() => Code;
}

/// <summary>
/// A typed name for a Datastar signal. The same object binds an input on the client
/// and reads the value in an endpoint, so the two sides cannot disagree about the name.
/// </summary>
public sealed record Signal<T>(string Name) : INamedSignal
{
    public Expr Ref => new("$" + Name);

    /// <summary>The signal's value. Only translated lambdas can use it: <c>TownName.Value</c> becomes <c>$name</c>.</summary>
    public T Value
    {
        get => throw ClientCode.NotTranslated();
        set => throw ClientCode.NotTranslated();
    }

    public static implicit operator Expr(Signal<T> signal) => signal.Ref;

    public Expr Set(Expr value) => new($"${Name} = {value.Code}");

    private string? attrSuffix;

    /// <summary>
    /// The suffix for keyed attributes such as <c>data-bind:new-title</c>. HTML lowercases attribute names,
    /// so Datastar reads kebab-case and converts it back to camelCase.
    /// </summary>
    internal string AttrSuffix => attrSuffix ??= ComputeAttrSuffix(Name);

    private static string ComputeAttrSuffix(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        foreach (var c in name)
        {
            if (char.IsUpper(c)) sb.Append('-').Append(char.ToLowerInvariant(c));
            else sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>
/// The signals that Datastar sent with a request. Minimal APIs bind this type through
/// <see cref="BindAsync"/>, so an endpoint can take it as a parameter.
/// </summary>
public sealed class Signals
{
    private readonly JsonElement root;

    private readonly HyperOptions options;

    private Signals(JsonElement root, HyperOptions options)
    {
        this.root = root;
        this.options = options;
    }

    /// <summary>Reads a signals group that the request sent. Groups whose names start with an underscore never arrive.</summary>
    public T? Get<T>() where T : ClientSignals =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(ClientSignals.NameOf(typeof(T)), out var value)
            ? HyperJson.Deserialize<T>(value, options.Json.Web)
            : null;

    public T? Get<T>(string instanceKey) where T : ClientSignals
    {
        var name = ClientSignals.NameOf(typeof(T), instanceKey);
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value)) return null;
        var signals = HyperJson.Deserialize<T>(value, options.Json.Web);
        signals?.SetInstanceKey(instanceKey);
        return signals;
    }

    public T? Get<T>(Signal<T> signal) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(signal.Name, out var value)
            ? HyperJson.Deserialize<T>(value, options.Json.Plain)
            : default;

    /// <summary>Reads the request's signals. Malformed JSON gets a 400 response, because the client sent it.</summary>
    public static async ValueTask<Signals?> BindAsync(HttpContext http)
    {
        var request = http.Request;
        var options = HyperOptions.For(http);
        HyperJson.Enter(options);
        try
        {
            if (HttpMethods.IsGet(request.Method))
            {
                // Datastar puts the signals of a GET request in the "datastar" query parameter.
                var query = request.Query["datastar"].ToString();
                if (query.Length == 0) return new Signals(default, options);
                using var parsed = JsonDocument.Parse(query);
                return new Signals(parsed.RootElement.Clone(), options);
            }

            if (request.ContentLength is 0) return new Signals(default, options);
            using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: http.RequestAborted);
            return new Signals(doc.RootElement.Clone(), options);
        }
        catch (JsonException e)
        {
            throw new BadHttpRequestException("The request's Datastar signals aren't valid JSON.", StatusCodes.Status400BadRequest, e);
        }
    }
}
