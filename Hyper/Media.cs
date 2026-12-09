namespace Hyper;

/// <summary>An image URL and its intrinsic dimensions, with optional responsive candidates.</summary>
public sealed record ImageSource(string Src, int Width, int Height, string? SrcSet = null, string? Sizes = null);

/// <summary>A picture candidate set that can match a media query or image type.</summary>
/// <remarks>Supply this source's own width and height when its aspect ratio differs from the fallback image.</remarks>
public sealed record PictureSource(
    string SrcSet,
    string? Media = null,
    string? Type = null,
    string? Sizes = null,
    int? Width = null,
    int? Height = null);

/// <summary>Controls when the browser loads an image. <see cref="ImageLoading.Auto"/> uses the browser default.</summary>
public enum ImageLoading { Auto, Eager, Lazy }

/// <summary>Hints how soon the browser should fetch an image relative to other resources. <see cref="Auto"/> omits the attribute.</summary>
public enum FetchPriority { Auto, High, Low }
