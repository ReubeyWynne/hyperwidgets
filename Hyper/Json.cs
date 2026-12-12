using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Hyper;

/// <summary>
/// The JSON settings for server values in the browser, signals in requests and patched signals. Hyper's own context
/// covers strings, numbers and other primitives. An app adds a context for its own types, such as its
/// <see cref="ClientSignals"/> groups, with <see cref="HyperOptions.AddJsonTypes"/>, and each host keeps its own. Without that context the app needs
/// reflection-based serialisation, which Native AOT and trimming turn off.
/// </summary>
internal static class HyperJson
{
    private static readonly AsyncLocal<HyperOptions?> ambient = new();

    /// <summary>
    /// Makes a host's JSON metadata the one that this request, and every task that it starts, uses. Generated code and
    /// widget builders serialise values without a request in their hands, so they read the host from here. Each request
    /// runs in its own execution context, so entering a host never changes another request's metadata.
    /// </summary>
    public static void Enter(HyperOptions options) => ambient.Value = options;

    private static JsonSettings Current => (ambient.Value ?? HyperOptions.Default).Json;

    /// <summary>The options for server values in Datastar expressions: camelCase names and enums as strings.</summary>
    public static JsonSerializerOptions Client => Current.Client;

    /// <summary>The options for signals groups that a request sent, which match property names in any case.</summary>
    public static JsonSerializerOptions Web => Current.Web;

    /// <summary>The options for single signals and for patched signals, which keep names as they are.</summary>
    public static JsonSerializerOptions Plain => Current.Plain;

    /// <summary>A string as a JSON literal.</summary>
    public static string String(string value) => JsonSerializer.Serialize(value, HyperJsonContext.Default.String);

    /// <summary>A value as JSON, using the metadata for its runtime type.</summary>
    public static string Serialize(object? value, JsonSerializerOptions options) =>
        value is null ? "null" : JsonSerializer.Serialize(value, Info(options, value.GetType()));

    public static T? Deserialize<T>(JsonElement element, JsonSerializerOptions options) =>
        (T?)element.Deserialize(Info(options, typeof(T)));

    private static JsonTypeInfo Info(JsonSerializerOptions options, Type type)
    {
        try
        {
            return options.GetTypeInfo(type);
        }
        catch (NotSupportedException e)
        {
            throw new NotSupportedException(
                $"Hyper has no JSON metadata for {type}. Add [JsonSerializable(typeof({type.Name}))] to a JsonSerializerContext " +
                "and register the context with HyperOptions.AddJsonTypes.", e);
        }
    }

}

/// <summary>The JSON options of one host: Hyper's own metadata after the app's contexts and, when it is on, reflection.</summary>
internal sealed class JsonSettings
{
    public JsonSettings(ImmutableList<IJsonTypeInfoResolver> app)
    {
        // The app's contexts come first, so that they can change how Hyper writes a primitive.
        IJsonTypeInfoResolver[] chain = [.. app, HyperJsonContext.Default, .. Reflection() is { } r ? [r] : Array.Empty<IJsonTypeInfoResolver>()];

        Client = new JsonSerializerOptions
        {
            PropertyNamingPolicy = new CamelNames(),
            DictionaryKeyPolicy = null,
            TypeInfoResolver = JsonTypeInfoResolver.Combine(chain),
        };
        if (StringEnums() is { } enums) Client.Converters.Add(enums);
        Web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = JsonTypeInfoResolver.Combine(chain) };
        Plain = new JsonSerializerOptions { TypeInfoResolver = JsonTypeInfoResolver.Combine(chain) };

        Client.MakeReadOnly();
        Web.MakeReadOnly();
        Plain.MakeReadOnly();
    }

    public JsonSerializerOptions Client { get; }
    public JsonSerializerOptions Web { get; }
    public JsonSerializerOptions Plain { get; }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Reflection is used only when it is on, and Native AOT and trimming turn it off.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Reflection is used only when it is on, and Native AOT and trimming turn it off.")]
    private static IJsonTypeInfoResolver? Reflection() =>
        JsonSerializer.IsReflectionEnabledByDefault ? new DefaultJsonTypeInfoResolver() : null;

    /// <summary>
    /// The converter that writes any enum as a string. It builds a generic converter per enum at run time, so Native AOT
    /// leaves it out. An AOT app sets <c>UseStringEnumConverter = true</c> on its own context instead.
    /// </summary>
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "The converter is created only when dynamic code is supported.")]
    private static JsonConverter? StringEnums() =>
        RuntimeFeature.IsDynamicCodeSupported ? new JsonStringEnumConverter() : null;

    private sealed class CamelNames : JsonNamingPolicy
    {
        public override string ConvertName(string name) => ClientNames.Camel(name);
    }
}

/// <summary>The types that Hyper writes and reads itself, and the primitives that server values usually are.</summary>
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(DateTime))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(Guid))]
[JsonSerializable(typeof(DateOnly))]
[JsonSerializable(typeof(TimeOnly))]
[JsonSerializable(typeof(UploadedFile))]
[JsonSerializable(typeof(UploadedFile[]))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
internal sealed partial class HyperJsonContext : JsonSerializerContext;
