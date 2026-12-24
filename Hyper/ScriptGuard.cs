namespace Hyper;

/// <summary>
/// Finds the attributes that only work with script, so that a page without script can refuse a widget that writes one.
/// The check covers the elements that widgets write. Text that a compiled template wrote earlier is not checked again.
/// </summary>
internal static class ScriptGuard
{
    // The Datastar attribute plugins and the plugins that Hyper adds. Styling hooks such as data-hw and data-state are not here.
    private static readonly string[] Plugins =
    [
        "attr", "bind", "class", "computed", "effect", "ignore", "indicator", "init", "json-signals", "on", "persist",
        "ref", "scroll-into-view", "show", "signals", "style", "text", "hyper",
    ];

    public static bool NeedsScript(string name)
    {
        if (!name.StartsWith("data-", StringComparison.Ordinal)) return false;
        var rest = name.AsSpan(5);
        foreach (var plugin in Plugins)
        {
            if (!rest.StartsWith(plugin, StringComparison.Ordinal)) continue;
            if (rest.Length == plugin.Length || rest[plugin.Length] is ':' or '-' or '_' or '.') return true;
        }
        return false;
    }

    public static void Check(RenderContext ctx, string name)
    {
        if (NeedsScript(name))
            throw ctx.Error($"A page without script can't render a widget that writes the attribute '{name}'. Remove the widget, or set Scripts to PageScripts.Hyper.");
    }
}
