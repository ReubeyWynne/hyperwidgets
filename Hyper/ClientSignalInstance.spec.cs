using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed partial class ClientSignalInstanceTests
{
    private sealed class Panel : ClientSignals
    {
        public int Count { get; set; }
    }

    [Fact]
    public void InstanceKeyAddsAValidatedSuffixAndKeepsTheDefaultName()
    {
        Assert.Equal("panel", new Panel().SignalName);
        Assert.Equal("panel_left", new Panel { InstanceKey = "left" }.SignalName);
        Assert.Throws<ArgumentException>(() => new Panel { InstanceKey = "bad.key" }.SignalName);
    }

    [Fact]
    public async Task BinderReadsAnInstanceGroupByKey()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"panel_left\":{\"count\":7}}"));
        context.Request.ContentLength = context.Request.Body.Length;
        var signals = await Signals.BindAsync(context);
        var panel = signals!.Get<Panel>("left")!;
        Assert.Equal(7, panel.Count);
        Assert.Equal("panel_left", panel.SignalName);
    }

    [Fact]
    public void LambdaUsesTheRuntimeInstanceName()
    {
        var panel = new Panel { InstanceKey = "left" };
        var widget = Text("x").On(Events.Click, () => panel.Count++);
        var attributes = Assert.IsType<Nodes.Attributes>(widget);
        Assert.Equal("$panel_left.count++", attributes.Attrs.Single(a => a.Name == "data-on:click").Value);
    }

    [Fact]
    public void InstanceKeyDoesNotEnterGroupJson()
    {
        var panel = new Panel { Count = 3, InstanceKey = "left" };
        Assert.Equal("{\"panel_left\":{\"count\":3}}", panel.ToJson());
    }
}
