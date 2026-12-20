using Inlay;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using System.Text;
using TUnit.Core;

namespace Hyper;

public class HtmlBufferTests
{
    [Test, ForAll(Iterations = 500)]
    public bool MixedWritesPreserveByteOffsets([From<Utf16>] string text, byte[] suffix)
    {
        using var output = new HtmlBuffer(1);
        output.Append('<').Append(text);
        var offset = output.Length;
        output.AppendUtf8(suffix);

        var prefix = Encoding.UTF8.GetBytes("<" + text);
        return offset == prefix.Length && output.Length == offset + suffix.Length
            && output.Written[..offset].SequenceEqual(prefix)
            && output.Written[offset..].SequenceEqual(suffix);
    }

    [Test]
    public async Task LargeWritesPreserveMultibyteTextAndReplaceAnUnpairedSurrogate()
    {
        using var output = new HtmlBuffer(1);
        var prefix = new string('x', 8191);
        output.AppendUtf8(Encoding.UTF8.GetBytes(prefix));
        output.Append('£').Append("界🌍\uD800");

        await Assert.That(output.ToString()).IsEqualTo(prefix + "£界🌍\uFFFD");
    }
}
