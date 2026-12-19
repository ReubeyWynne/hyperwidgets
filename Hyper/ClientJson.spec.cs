namespace Hyper.Tests;

/// <summary>The fast paths of <see cref="ClientJson.Value"/> must write exactly what the JSON serialiser writes.</summary>
public sealed class ClientJsonTests
{
    public static TheoryData<object?> Values() =>
    [
        (object?)null, true, false, 0, -7, int.MaxValue, 0L, long.MinValue,
        0.0, -0.0, 1.5, 100.0, 123.4, 1e-7, 1e21, 0.1 + 0.2, double.MaxValue, double.Epsilon,
        "", "/play/abc123/select/5", "Find a town", "a:b,c;d!e?f(g)[h]{i}=j*k#l%m~n|o^p q",
    ];

    [Theory]
    [MemberData(nameof(Values))]
    public void AFastPathMatchesTheSerialiser(object? value) =>
        Assert.Equal(Serialised(value), ClientJson.Value(value));

    [Fact]
    public void EveryPlainCharacterMatchesTheSerialiser()
    {
        for (var c = (char)32; c < 127; c++)
            Assert.Equal(Serialised(c.ToString()), ClientJson.Value(c.ToString()));
    }

    private static string Serialised(object? value) =>
        HyperJson.Serialize(value, HyperJson.Client).Replace("@", "\\u0040").Replace("$", "\\u0024").Replace("`", "\\u0060");
}
