using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Hyper;

/// <summary>
/// A group of client signals with typed properties. Lambdas that the generator translates read and write the
/// properties as Datastar signals: <c>camera.Zoom</c> becomes <c>$camera.zoom</c>. The group's name is the class
/// name in camelCase, or the name in <see cref="SignalNameAttribute"/>. A name that starts with an underscore keeps
/// the signals in the browser, because Datastar leaves them out of requests.
/// </summary>
/// <remarks>
/// On the server, an instance holds initial values for <see cref="WidgetModifiers.Signals(Widget, ClientSignals, bool)"/>,
/// or the values that a request sent. Inside a translated lambda, the instance only names the group.
/// </remarks>
public abstract class ClientSignals : INamedSignal
{
    string INamedSignal.Name => NameOf(this);

    private static readonly ConcurrentDictionary<Type, string> Names = new();
    private string? instanceKey;

    /// <summary>An optional identifier for a repeated instance of the same signals group.</summary>
    [JsonIgnore]
    public string? InstanceKey { get => instanceKey; init => instanceKey = value; }

    internal void SetInstanceKey(string key) => instanceKey = key;

    public static string NameOf(Type type) => Names.GetOrAdd(type, static t =>
        ClientNames.Check(t.GetCustomAttribute<SignalNameAttribute>()?.Name ?? ClientNames.Camel(t.Name), t.Name));

    public static string NameOf(ClientSignals signals) => NameOf(signals.GetType(), signals.InstanceKey);

    internal static string NameOf(Type type, string? instanceKey)
    {
        var name = NameOf(type);
        if (instanceKey is null) return name;
        if (instanceKey.Length == 0 || !char.IsAsciiLetterOrDigit(instanceKey[0])
            || !instanceKey.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            || (name + "_" + instanceKey).Contains("__", StringComparison.Ordinal))
            throw new ArgumentException("A signal instance key must start with an ASCII letter or digit and may contain single underscores.", nameof(instanceKey));
        return name + "_" + instanceKey;
    }

    /// <summary>The group's name in the browser, such as <c>_camera</c>.</summary>
    [JsonIgnore]
    public string SignalName => NameOf(this);

    /// <summary>The group as a Datastar signals object, such as <c>{"_camera":{"x":0}}</c>.</summary>
    public string ToJson() => ClientJson.Object([(SignalName, this)]);
}

/// <summary>Sets the browser name of a <see cref="ClientSignals"/> group, for example to start it with an underscore.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SignalNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>
/// Marks a delegate parameter whose lambda the generator translates into a Datastar expression. The method must have
/// an overload that takes <see cref="Expr"/> in the same position, which the translated call uses.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class ClientLambdaAttribute : Attribute;

/// <summary>
/// Declares a Datastar attribute plugin as a typed extension method. The generator implements the partial method:
/// it adds <c>data-name</c> with a JSON object of the arguments. A <see cref="ClientSignals"/> argument becomes the
/// group's name, so the plugin can read and write the signals.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DatastarAttributeAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>
/// Declares a Datastar action plugin as a typed method. Inside a translated lambda, a call becomes <c>@name(...)</c>.
/// The generator implements the partial method, which throws if server code calls it.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DatastarActionAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>Values that only exist in the browser. Translated lambdas can read them.</summary>
public static class Browser
{
    /// <summary><c>Date.now()</c>: milliseconds since 1970 by the browser's clock.</summary>
    public static double Now => throw ClientCode.NotTranslated();

    /// <summary><c>window.open(url, target)</c>.</summary>
    public static void Open(string url, string target = "_self") => throw ClientCode.NotTranslated();
}

/// <summary>Runtime support for translated lambdas. Generated code calls these methods.</summary>
public static class ClientCode
{
    public static Exception NotTranslated() => new InvalidOperationException(
        "This member only exists in the browser. Use it inside a lambda that the generator translates, and check the HW0002 diagnostics.");

    /// <summary>
    /// Joins the static parts of a translated expression with its server values. Each value goes in as a JSON literal,
    /// so a value can't end a string early or add code.
    /// </summary>
    public static Expr Join(string[] parts, object?[] values)
    {
        if (values.Length == 0) return new(parts[0]);
        if (values.Length == 1)
        {
            var v0 = values[0] is RawCode r0 ? r0.Code : ClientJson.Value(values[0]);
            return new(string.Concat(parts[0], v0, parts[1]));
        }
        if (values.Length == 2)
        {
            var v0 = values[0] is RawCode r0 ? r0.Code : ClientJson.Value(values[0]);
            var v1 = values[1] is RawCode r1 ? r1.Code : ClientJson.Value(values[1]);
            return new(string.Concat(parts[0], v0, parts[1], v1, parts[2]));
        }
        var sb = new StringBuilder(parts[0]);
        for (var i = 0; i < values.Length; i++)
            sb.Append(values[i] is RawCode r ? r.Code : ClientJson.Value(values[i])).Append(parts[i + 1]);
        return new(sb.ToString());
    }

    /// <summary>A server value that names a <see cref="Signal{T}"/>: it goes in as <c>$name</c>, not as JSON.</summary>
    public static object SignalRef<T>(Signal<T> signal) => new RawCode("$" + ClientNames.Check(signal.Name, "a Signal"));

    public static object SignalPropertyRef(ClientSignals signals, string property) =>
        new RawCode("$" + ClientSignals.NameOf(signals) + "." + property);

    /// <summary>
    /// The Datastar action name for a route's verb, such as <c>post</c>. Only the five known verbs are accepted, so a
    /// route can't put other text into the action name.
    /// </summary>
    public static object RouteVerb(IRoute route) => new RawCode(VerbName(route));

    /// <summary>The Datastar action name for a stream. Another verb than GET would repeat a write.</summary>
    public static object StreamRouteVerb(IRoute route) => new RawCode(StreamVerb(route));

    /// <summary>The Datastar options for one request to a route. Non-GET writes disable automatic retries.</summary>
    public static object RouteOptions(IRoute route, bool form = false) =>
        new RawCode(Widgets.RouteOptionsText(VerbName(route), form));

    /// <summary>The options of a route request with a <see cref="SignalFilter"/>. Generated code calls it.</summary>
    public static object RouteOptions(IRoute route, SignalFilter signals) =>
        new RawCode(Widgets.RouteOptionsText(VerbName(route), false, signals));

    /// <summary>The options of a URL request with a <see cref="SignalFilter"/>. Generated code calls it.</summary>
    public static object UrlOptions(string verb, SignalFilter signals) =>
        new RawCode(Widgets.RouteOptionsText(verb, false, signals));

    /// <summary>The options of a stream with a <see cref="SignalFilter"/>. Generated code calls it.</summary>
    public static object StreamOptions(bool reopen, SignalFilter signals) =>
        new RawCode(", " + Widgets.StreamOptions(reopen, signals));

    internal static string StreamVerb(IRoute route) => VerbName(route) is "get" ? "get"
        : throw new InvalidOperationException($"Listen can't open a route with the verb '{route.Method}', because only a GET request is safe to repeat.");

    internal static string VerbName(IRoute route) => (route.Method ?? "").ToLowerInvariant() switch
    {
        "get" => "get",
        "post" => "post",
        "put" => "put",
        "patch" => "patch",
        "delete" => "delete",
        _ => throw new InvalidOperationException($"The route verb '{route.Method}' is not GET, POST, PUT, PATCH or DELETE."),
    };

    private sealed record RawCode(string Code);

    // The compiler puts a lambda's closure classes inside the type that declares the lambda. Annotating that type with
    // NonPublicNestedTypes makes the trimmer and Native AOT keep every nested type with all its members and their
    // metadata, so the fields that Closures reads survive. The generator passes the declaring type, so the app's own
    // code is still trimmed.
    private const DynamicallyAccessedMemberTypes Nested = DynamicallyAccessedMemberTypes.NonPublicNestedTypes;

    /// <summary>The containing instance that a lambda captured. <typeparamref name="T"/> is the type that declares the lambda.</summary>
    public static T This<[DynamicallyAccessedMembers(Nested)] T>(Delegate lambda) where T : class
    {
        if (lambda.Target is T direct) return direct;
        return (T)(Closures.Find(lambda, typeof(T), "<>4__this")
            ?? throw new InvalidOperationException($"The lambda didn't capture an instance of {typeof(T).Name}."));
    }

    /// <summary>A local variable or parameter that a lambda captured. <paramref name="owner"/> is the type that declares the lambda.</summary>
    public static T Local<T>(Delegate lambda, [DynamicallyAccessedMembers(Nested)] Type owner, string name) =>
        (T)Closures.Find(lambda, owner, name)!;

    /// <summary>
    /// Reads captured variables from the compiler's closure classes. The compiler stores each captured local in a field
    /// with the local's name, the containing instance in <c>&lt;&gt;4__this</c>, and an outer scope's closure in a field
    /// whose name starts with <c>CS$&lt;&gt;8__locals</c>. The path to each variable is found once per closure type.
    /// </summary>
    private static class Closures
    {
        private static readonly ConcurrentDictionary<(Type, string), FieldInfo[]?> Paths = new();

        public static object? Find(Delegate lambda, [DynamicallyAccessedMembers(Nested)] Type owner, string name)
        {
            var target = lambda.Target ?? throw new InvalidOperationException($"The lambda captured nothing, so '{name}' isn't available.");
            var type = target.GetType();
            if (!IsNestedIn(type, owner))
                throw new InvalidOperationException($"The lambda's closure {type.Name} isn't nested in {owner.Name}, so its fields may have been trimmed.");
            var path = Paths.GetOrAdd((type, name), static key => Search(key.Item1, key.Item2, 0))
                ?? throw new InvalidOperationException($"Can't find the captured variable '{name}' in {type.Name}.");
            object? value = target;
            foreach (var field in path) value = field.GetValue(value);
            return value;
        }

        private static bool IsNestedIn(Type type, Type owner)
        {
            for (var t = type.DeclaringType; t is not null; t = t.DeclaringType)
                if (t == owner) return true;
            return false;
        }

        // Find checks that every closure type is nested in the annotated owner, and an outer closure is nested in the
        // same owner, so the annotation has kept the fields that this method reads.
        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Closure types are nested in the owner, whose annotation keeps all their members.")]
        private static FieldInfo[]? Search(Type type, string name, int depth)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            if (depth > 8) return null;
            if (type.GetField(name, flags) is { } field) return [field];
            foreach (var outer in type.GetFields(flags).Where(f => f.Name.StartsWith("CS$<>8__locals", StringComparison.Ordinal)))
                if (Search(outer.FieldType, name, depth + 1) is { } rest) return [outer, .. rest];
            return null;
        }
    }
}

/// <summary>Writes server values as JavaScript literals that Datastar can't misread.</summary>
internal static class ClientJson
{
    /// <summary>
    /// A value as JSON. Datastar rewrites <c>@name(</c> into an action call anywhere in an expression, even inside a
    /// string, so <c>@</c> is escaped. <c>$</c> and the backtick are escaped too, so that no rewrite can match.
    /// </summary>
    public static string Value(object? value) => value switch
    {
        // The common values skip the serialiser. Each fast path writes exactly what the serialiser would.
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
        long l => l.ToString(System.Globalization.CultureInfo.InvariantCulture),
        double d when double.IsFinite(d) => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        string text when !text.AsSpan().ContainsAnyExcept(PlainText) => string.Concat("\"", text, "\""),
        _ => Guard(HyperJson.Serialize(value, HyperJson.Client)),
    };

    /// <summary>Characters that need no escape in JSON or in a Datastar expression, such as those of most URLs.</summary>
    private static readonly SearchValues<char> PlainText =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/_.-:,;!?()[]{}=*#%~|^ ");

    /// <summary>
    /// A string as a JavaScript string literal. It escapes the same characters as the generator's translator:
    /// quotes, backslashes, control characters, <c>@</c>, <c>$</c>, the backtick, and the HTML characters. Other
    /// characters stay as they are, so a compiled template can still find its markers in the output.
    /// </summary>
    public static string String(string value)
    {
        // Most URLs need no escapes: one allocation for the result, and a vectorised search to find that out.
        var first = value.AsSpan().IndexOfAny(Escaped);
        if (first < 0) return string.Concat("\"", value, "\"");

        var length = value.Length + 2;
        foreach (var c in value.AsSpan(first))
            length += EscapeLength(c) - 1;

        return string.Create(length, value, static (span, value) =>
        {
            span[0] = '"';
            var at = 1;
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': span[at++] = '\\'; span[at++] = '"'; break;
                    case '\\': span[at++] = '\\'; span[at++] = '\\'; break;
                    case '\n': span[at++] = '\\'; span[at++] = 'n'; break;
                    case '\r': span[at++] = '\\'; span[at++] = 'r'; break;
                    case '\t': span[at++] = '\\'; span[at++] = 't'; break;
                    default:
                        if (EscapeLength(c) == 1)
                        {
                            span[at++] = c;
                            break;
                        }
                        span[at++] = '\\';
                        span[at++] = 'u';
                        ((int)c).TryFormat(span[at..], out _, "x4");
                        at += 4;
                        break;
                }
            }
            span[at] = '"';
        });
    }

    private static readonly SearchValues<char> Escaped = SearchValues.Create(
        "\"\\@$`<>&'\u2028\u2029" + new string([.. Enumerable.Range(0, 0x20).Select(i => (char)i)]));

    /// <summary>How many characters <see cref="String"/> writes for one character.</summary>
    private static int EscapeLength(char c) => c switch
    {
        '"' or '\\' or '\n' or '\r' or '\t' => 2,
        '@' or '$' or '`' or '<' or '>' or '&' or '\'' or < ' ' or '\u2028' or '\u2029' => 6,
        _ => 1,
    };

    private static string Guard(string json) =>
        json.Replace("@", "\\u0040").Replace("$", "\\u0024").Replace("`", "\\u0060");

    /// <summary>A JSON object of named values. A signals group becomes its name, so that a plugin can find it.</summary>
    public static string Object(IEnumerable<(string Name, object? Value)> values)
    {
        var sb = new StringBuilder("{");
        foreach (var (name, value) in values)
        {
            if (sb.Length > 1) sb.Append(',');
            sb.Append(Value(name)).Append(':').Append(Value(value));
        }
        return sb.Append('}').ToString();
    }
}

/// <summary>The naming rules that the generator also follows, so the two sides agree on every name.</summary>
internal static partial class ClientNames
{
    /// <summary>Lowercases the first character: <c>ClientX</c> becomes <c>clientX</c>.</summary>
    public static string Camel(string name) =>
        name.Length == 0 || char.IsLower(name[0]) ? name : char.ToLowerInvariant(name[0]) + name[1..];

    /// <summary>
    /// The form of a name in an attribute key. HTML lowercases attribute names, so Datastar reads kebab-case and
    /// converts it back: <c>rowSignals</c> becomes <c>row-signals</c>.
    /// </summary>
    public static string Kebab(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name)
        {
            if (char.IsUpper(c)) sb.Append('-').Append(char.ToLowerInvariant(c));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static string Check(string name, string what) =>
        Identifier().IsMatch(name) ? name : throw new ArgumentException($"'{name}' isn't a valid signal name for {what}.");

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")]
    internal static partial Regex Identifier();
}

/// <summary>Builds the attributes of declared Datastar attribute plugins.</summary>
public static class ClientPlugins
{
    /// <summary>Adds <c>data-name</c> with a JSON object of the arguments. Generated plugin methods call this.</summary>
    public static Widget Attribute(Widget child, string name, params (string Name, object? Value)[] arguments) =>
        child.Attr("data-" + name, ClientJson.Object(arguments.Select(a => (a.Name, Reference(a.Value)))));

    private static object? Reference(object? value) => value switch
    {
        ClientSignals s => s.SignalName,
        _ => value,
    };
}
