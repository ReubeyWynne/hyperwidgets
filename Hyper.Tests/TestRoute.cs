namespace Hyper.Tests;

/// <summary>A hand-written route, standing in for what the route generator writes.</summary>
public sealed record TestRoute(string Method, string Url) : IRoute;
