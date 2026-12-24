namespace Hyper;

/// <summary>A signal or a signals group that a <see cref="SignalFilter"/> can name.</summary>
public interface INamedSignal
{
    string Name { get; }
}

/// <summary>
/// Which signals a request sends. A <c>GET</c> request sends <see cref="None"/> unless you give a filter, because its
/// signals go into the address. Other requests send <see cref="All"/>. Signals whose names start with an underscore never
/// leave the browser, whatever the filter says.
/// </summary>
public sealed class SignalFilter
{
    private SignalFilter(string? option) => Option = option;

    /// <summary>Every signal on the page.</summary>
    public static SignalFilter All { get; } = new(null);

    /// <summary>No signal.</summary>
    public static SignalFilter None { get; } = new("filterSignals: {include: /(?!)/}");

    /// <summary>Only the named signals. A signals group includes every signal in it.</summary>
    public static SignalFilter Only(params INamedSignal[] signals)
    {
        ArgumentNullException.ThrowIfNull(signals);
        if (signals.Length == 0) return None;
        var names = new string[signals.Length];
        for (var i = 0; i < signals.Length; i++)
        {
            var name = ClientNames.Check(signals[i].Name, nameof(SignalFilter));
            if (name.StartsWith('_'))
                throw new ArgumentException($"'{name}' stays in the browser, so a request can't send it.", nameof(signals));
            names[i] = name.Replace(".", "\\.", StringComparison.Ordinal);
        }
        return new($"filterSignals: {{include: /^({string.Join('|', names)})(\\.|$)/}}");
    }

    /// <summary>The Datastar option for the filter, or null when the request sends every signal.</summary>
    internal string? Option { get; }
}
