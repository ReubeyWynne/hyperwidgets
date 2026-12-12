using System.Text.Json.Serialization;

namespace Hyper;

/// <summary>
/// One file that a file input put into its signal. Datastar reads the file in the browser and sends its bytes as base64
/// text with the request, so an endpoint reads the signal as <c>UploadedFile[]</c> and never sees a multipart body.
/// </summary>
/// <param name="Name">The file name on the viewer's device.</param>
/// <param name="Contents">The file's bytes as base64 text.</param>
/// <param name="Mime">The media type that the browser reported.</param>
public sealed record UploadedFile(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("contents")] string Contents,
    [property: JsonPropertyName("mime")] string Mime)
{
    /// <summary>Decodes <see cref="Contents"/>.</summary>
    public byte[] ReadBytes() => Convert.FromBase64String(Contents);
}
