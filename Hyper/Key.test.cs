namespace Hyper.Tests;

public sealed class KeyTests
{
    [Theory]
    [InlineData("todo-1")]
    [InlineData("Rail_Map")]
    [InlineData("7")]
    public void AValidStringBecomesAKeyImplicitly(string text)
    {
        Key key = text;
        Assert.Equal(text, key.Value);
        Assert.Equal(text, key.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("/regions/todos")]
    [InlineData("a.b")]
    [InlineData("quote\"")]
    [InlineData("caf\u00e9")]
    public void AnInvalidStringThrowsWhereItIsWritten(string text) =>
        Assert.Throws<ArgumentException>(() => new Key(text));

    [Fact]
    public void ALongKeyThrows() => Assert.Throws<ArgumentException>(() => new Key(new string('a', Key.MaxLength + 1)));

    [Fact]
    public void ANullStringConvertsToANullKey()
    {
        string? text = null;
        Key? key = text;
        Assert.Null(key);
    }

    [Theory]
    [InlineData("0.1.0-alpha.4", "0-1-0-alpha-4")]
    [InlineData("/regions/releases/kit", "regions-releases-kit")]
    [InlineData("  Hello,  World! ", "Hello-World")]
    public void FromCleansDataIntoAKey(string data, string expected) => Assert.Equal(expected, Key.From(data).Value);

    [Fact]
    public void FromThrowsWhenNothingUsableIsLeft() => Assert.Throws<ArgumentException>(() => Key.From("..."));

    [Fact]
    public void KeysWithTheSameTextAreEqual()
    {
        Assert.Equal(new Key("a"), new Key("a"));
        Assert.NotEqual(new Key("a"), new Key("b"));
        Assert.Equal(new Key("a").GetHashCode(), new Key("a").GetHashCode());
    }

    [Fact]
    public void ThenAppendsAValidatedSuffix()
    {
        Assert.Equal("todo-row", new Key("todo").Then("row").Value);
        Assert.Throws<ArgumentException>(() => new Key("todo").Then("a b"));
    }

    [Fact]
    public void AWidgetWithABadKeyFailsWhereTheKeyIsWritten() =>
        Assert.Throws<ArgumentException>(() => Widgets.Text("x", key: "not valid"));

    [Fact]
    public void ACommandTargetsAValidatedKey()
    {
        Assert.Equal("dlg", Command.ShowModal("dlg").Target.Value);
        Assert.Throws<ArgumentException>(() => Command.ShowModal("a b"));
    }
}
