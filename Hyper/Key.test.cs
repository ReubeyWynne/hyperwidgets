using TUnit.Core;

namespace Hyper;

public class KeyTests
{
    [Test, global::Inlay.Property(Iterations = 500)]
    public void ValidationAndConstructionAgree(string input)
    {
        var valid = Key.IsValid(input);
        Key key;
        try
        {
            key = new Key(input);
        }
        catch (ArgumentException) when (!valid)
        {
            return;
        }

        if (!valid || key.Value != input)
            throw new InvalidOperationException("Construction accepted an invalid key or changed its value.");
    }

    [Test]
    public void SuffixSeparatorCountsTowardsTheLengthLimit()
    {
        var prefix = new Key(new string('a', Key.MaxLength - 2));
        if (prefix.Then("b").Value.Length != Key.MaxLength)
            throw new InvalidOperationException("The suffix did not fill the remaining space.");

        try
        {
            prefix.Then("bc");
        }
        catch (ArgumentException)
        {
            return;
        }

        throw new InvalidOperationException("The key exceeded the length limit.");
    }
}
