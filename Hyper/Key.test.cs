using CsCheck;
using Inlay;
using TUnit.Core;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;

namespace Hyper;

public sealed class ValidKey : IGenerator<string>
{
    public static Gen<string> Generate() =>
        Gen.String[Gen.Char["abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_"], 1, 128];
}

public class KeyTests
{
    [Test, ForAll]
    public bool ValidKeysPreserveTheirValue([From<ValidKey>] string input) =>
        Key.IsValid(input) && new Key(input).Value == input;

    [Test, ForAll]
    public async Task InvalidCharactersAreRejected([From<ValidKey>] string input)
    {
        var invalid = input[..^1] + "/";
        await Assert.That(Key.IsValid(invalid)).IsFalse();
        await Assert.That(() => new Key(invalid)).Throws<ArgumentException>();
    }

    [Test, ForAll]
    public async Task ConstructionAgreesWithValidation([From<Utf16>] string input)
    {
        if (Key.IsValid(input))
            await Assert.That(new Key(input).Value).IsEqualTo(input);
        else
            await Assert.That(() => new Key(input)).Throws<ArgumentException>();
    }

    [Test]
    public async Task SuffixSeparatorCountsTowardsTheLengthLimit()
    {
        var prefix = new Key(new string('a', 126));
        await Assert.That(prefix.Then("b").Value.Length).IsEqualTo(128);
        await Assert.That(() => prefix.Then("bc")).Throws<ArgumentException>();
    }
}
