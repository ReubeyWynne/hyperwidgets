using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>Assigns, logs, attaches, and formats one correlation ID per failing request.</summary>
internal static class ErrorCorrelation
{
    private static readonly object ItemKey = new();

    internal const string HeaderName = "X-Correlation-Id";

    internal static string IdFor(HttpContext http)
    {
        if (http.Items.TryGetValue(ItemKey, out var existing) && existing is string id)
            return id;

        var resolved = Activity.Current is { TraceId: var traceId } && traceId != default
            ? traceId.ToString()
            : !string.IsNullOrWhiteSpace(http.TraceIdentifier)
                ? http.TraceIdentifier
                : Guid.NewGuid().ToString("N")[..16];

        http.Items[ItemKey] = resolved;
        return resolved;
    }

    internal static void AttachHeader(HttpContext http, string correlationId)
    {
        if (!http.Response.HasStarted && !http.Response.Headers.ContainsKey(HeaderName) && IsSafeHeaderValue(correlationId))
            http.Response.Headers[HeaderName] = correlationId;
    }

    internal static string FormatMessage(string message, HttpContext http, string correlationId) =>
        HyperOptions.For(http).ShowErrorCorrelationId
            ? $"{message}\nReference: {correlationId}"
            : message;

    internal static string SectionErrorMessage(Exception e, HttpContext http, string? correlationId = null)
    {
        var id = correlationId ?? IdFor(http);
        var message = e is OperationCanceledException
            ? "This section took too long to load."
            : "This section failed to load.";
        return FormatMessage(message, http, id);
    }

    internal static byte[] GenericErrorHtml(HttpContext http, string correlationId) =>
        Encoding.UTF8.GetBytes($"""<div id="app" class="w" style="padding:24px"><div class="w layout-error">{Html.Text(FormatMessage(PageRenderer.GenericLayoutError, http, correlationId))}</div></div>""");

    private static bool IsSafeHeaderValue(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (var c in value)
        {
            if (c is < ' ' or > '~') return false;
        }
        return true;
    }
}
