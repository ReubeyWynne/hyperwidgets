namespace Hyper;

/// <summary>Optional metadata for a full document response. Null values omit their corresponding tags.</summary>
/// <remarks>The renderer uses the page title for Open Graph and writes the supplied URLs without resolving them.</remarks>
public sealed record PageMetadata(string? Description = null, string? CanonicalUrl = null, string? SocialImage = null);
