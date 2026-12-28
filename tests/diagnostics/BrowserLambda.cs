using System;
using Hyper;
using static Hyper.Widgets;

namespace ConsumerFixtures;

public sealed class BrowserLambda
{
    private static readonly Signal<double> Value = new("value");

    public Widget Build() => Text("value").Show(() => Math.Round(Value.Value, 2) > 0);
}
