using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Hyper;

/// <summary>
/// The nonce that Hyper writes on every script tag of a response, so that an app can send a Content-Security-Policy
/// with <c>script-src 'nonce-…'</c> instead of <c>'unsafe-inline'</c>. Datastar evaluates its expressions with
/// <c>Function</c>, so the policy still needs <c>'unsafe-eval'</c>.
/// </summary>
public interface IScriptNonceFeature
{
    string Nonce { get; }
}

public static class ScriptNonce
{
    private sealed record Feature(string Nonce) : IScriptNonceFeature;

    /// <summary>Sets the nonce for this response. Call it from the middleware that writes the policy header.</summary>
    public static void SetScriptNonce(this HttpContext http, string nonce)
    {
        // A nonce is base64, so it needs no escaping in an attribute or in the header.
        if (nonce.Length == 0 || !nonce.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '=' or '-' or '_'))
            throw new ArgumentException("A script nonce must be base64 text.", nameof(nonce));
        http.Features.Set<IScriptNonceFeature>(new Feature(nonce));
    }

    /// <summary>The nonce for this response, or null when the app sends no policy that needs one.</summary>
    public static string? GetScriptNonce(this HttpContext http) => http.Features.Get<IScriptNonceFeature>()?.Nonce;

    /// <summary>A new random nonce of 128 bits.</summary>
    public static string Create() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// Gives every request a new nonce, and sends a policy that allows only the scripts that carry it. The
    /// <paramref name="policy"/> callback receives the nonce and returns the whole header value.
    /// </summary>
    public static IApplicationBuilder UseScriptNonces(this IApplicationBuilder app, Func<string, string>? policy = null)
    {
        policy ??= nonce => $"script-src 'nonce-{nonce}' 'unsafe-eval'; object-src 'none'; base-uri 'none'";
        return app.Use((http, next) =>
        {
            var nonce = Create();
            http.SetScriptNonce(nonce);
            http.Response.Headers.ContentSecurityPolicy = policy(nonce);
            return next(http);
        });
    }
}
