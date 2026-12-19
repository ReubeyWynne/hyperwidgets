using System.Text;
using TUnit.Core;

namespace Hyper;

public class HtmlBufferTests
{
    [Test, global::Inlay.Property(Iterations = 500)]
    public void MixedWritesPreserveByteOffsets(string text, byte[] suffix)
    {
        using var output = new HtmlBuffer(1);
        output.Append('<').Append(text);
        var offset = output.Length;
        output.AppendUtf8(suffix);

        var prefix = Encoding.UTF8.GetBytes("<" + text);
        if (offset != prefix.Length || output.Length != offset + suffix.Length)
            throw new InvalidOperationException("The reported byte offsets differ from the encoded lengths.");

        if (!output.Written[..offset].SequenceEqual(prefix) || !output.Written[offset..].SequenceEqual(suffix))
            throw new InvalidOperationException("The buffer changed the encoded prefix or the raw suffix.");
    }

    [Test]
    public void LargeWritesPreserveMultibyteTextAndReplaceAnUnpairedSurrogate()
    {
        using var output = new HtmlBuffer(1);
        var prefix = new string('x', 8191);
        output.AppendUtf8(Encoding.UTF8.GetBytes(prefix));
        output.Append('£').Append("界🌍\uD800");

        if (output.ToString() != prefix + "£界🌍\uFFFD")
            throw new InvalidOperationException("UTF-8 output changed after a large write.");
    }
}
