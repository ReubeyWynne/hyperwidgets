using System.Text;
using TUnit.Core;

namespace Hyper;

internal sealed partial class HtmlBuffer
{
    public class EncodingTests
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
                throw new InvalidOperationException("The buffer counted characters instead of UTF-8 bytes.");

            if (!output.Written[..offset].SequenceEqual(prefix) || !output.Written[offset..].SequenceEqual(suffix))
                throw new InvalidOperationException("The buffer changed the encoded prefix or the raw suffix.");
        }

        [Test]
        public void GrowthPreservesMultibyteTextAndReplacesAnUnpairedSurrogate()
        {
            using var output = new HtmlBuffer(1);
            var capacity = output.buffer.Length;
            var prefix = new string('x', capacity - 1);
            output.AppendUtf8(Encoding.UTF8.GetBytes(prefix));
            output.Append('£').Append("界🌍\uD800");

            if (output.buffer.Length <= capacity || output.ToString() != prefix + "£界🌍\uFFFD")
                throw new InvalidOperationException("UTF-8 output changed across the original buffer boundary.");
        }
    }
}
