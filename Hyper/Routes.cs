namespace Hyper;

/// <summary>
/// Marks a <c>partial record</c> as a route. The pattern is a verb, one space and a template, such as
/// <c>"POST /todos/{Id}/toggle"</c>. Hyper generates the URL builder and endpoint. ASP.NET Core binds the request.
/// </summary>
/// <param name="pattern">The verb (GET, POST, PUT, PATCH or DELETE), one space and a template that starts with <c>/</c>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RouteAttribute(string pattern) : Attribute
{
    /// <summary>The verb and the template, for example <c>GET /todos/{Id}/toggle</c>.</summary>
    public string Pattern { get; } = pattern;

    /// <summary>
    /// Set it when another server handles the route. The record has no <c>Handle</c> method and gets no endpoint,
    /// but it still builds URLs.
    /// </summary>
    public bool External { get; init; }

    /// <summary>
    /// The name of the group that maps this route. <c>MapRoutes(group)</c> maps only the routes that declare that name,
    /// and <c>MapRoutes()</c> maps only the routes that have none. Use groups to give sets of routes different layouts.
    /// </summary>
    public string? Group { get; init; }
}

/// <summary>
/// A request that the server can map to an endpoint. Make it from the client with <see cref="Widgets.Call(IRoute)"/>,
/// <see cref="Widgets.Submit(IRoute)"/> or <see cref="Widgets.Listen(IRoute, bool)"/>, which work as an action and inside a translated lambda. The route generator implements it.
/// </summary>
public interface IRoute
{
    /// <summary>The HTTP verb: <c>GET</c>, <c>POST</c>, <c>PUT</c>, <c>PATCH</c> or <c>DELETE</c>. Any other value makes <c>Call</c> throw.</summary>
    string Method { get; }

    /// <summary>The path and query string of the request, escaped.</summary>
    string Url { get; }
}
