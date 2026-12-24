using System.Buffers;
using System.Diagnostics.CodeAnalysis;

namespace Hyper;

/// <summary>
/// The name of an element that patches and overlay commands target. A key becomes the element's DOM id, so it is
/// checked when it is made: it must be 1 to 128 characters long and use only ASCII letters, digits, hyphens and
/// underscores. A string converts to a key implicitly, so <c>key: "todo-1"</c> still works, and a bad value throws
/// at the place that wrote it instead of producing a page that silently ignores patches.
/// </summary>
public sealed record Key
{
    public const int MaxLength = 128;

    private static readonly SearchValues<char> AllowedChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_");

    /// <summary>The key's text, which is also the DOM id.</summary>
    public string Value { get; }

    /// <summary>Makes a key from text that the caller controls.</summary>
    /// <exception cref="ArgumentException">The text is empty, too long or has a character that a key cannot hold.</exception>
    public Key(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = Validate(value);
    }

    /// <summary>
    /// Makes a key from data, such as a version number or a user's text, by replacing each run of invalid characters
    /// with one hyphen. The result is a key, or an exception when nothing usable is left.
    /// </summary>
    public static Key From(string data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var sb = new System.Text.StringBuilder(data.Length);
        foreach (var c in data)
        {
            if (IsAllowed(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return new Key(sb.ToString().Trim('-'));
    }

    /// <summary>Tests a string without throwing.</summary>
    public static bool IsValid([NotNullWhen(true)] string? value) =>
        value is { Length: > 0 and <= MaxLength } && !value.AsSpan().ContainsAnyExcept(AllowedChars);

    /// <summary>A key with a suffix, such as <c>todo</c> and <c>row</c> to <c>todo-row</c>.</summary>
    public Key Then(string part) => new($"{Value}-{part}");

    // A compiled template records with marker text where data goes. The marker is not a valid key, so it passes here
    // and the template checks the real value on each render.
    private Key(string marker, bool _) => Value = marker;

    [return: NotNullIfNotNull(nameof(value))]
    public static implicit operator Key?(string? value) =>
        value is null ? null
        : value.Contains(Markers.StringStart) ? new Key(value, false)
        : new Key(value);

    public override string ToString() => Value;

    public bool Equals(Key? other) => other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    private static bool IsAllowed(char c) => AllowedChars.Contains(c);

    internal static string Validate(string value)
    {
        if (value.Length == 0) throw new ArgumentException("A key can't be empty.", nameof(value));
        if (value.Length > MaxLength) throw new ArgumentException($"A key can have at most {MaxLength} characters, but '{value}' has {value.Length}.", nameof(value));
        if (value.AsSpan().ContainsAnyExcept(AllowedChars))
            throw new ArgumentException($"'{value}' isn't a valid key. Use ASCII letters, digits, hyphens and underscores. Key.From(text) cleans up data.", nameof(value));
        return value;
    }
}
