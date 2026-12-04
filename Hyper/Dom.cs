namespace Hyper;

// Typed views of browser objects. They only exist for translated lambdas: the generator turns each member into the
// same member in camelCase, so e.ClientX becomes evt.clientX. On the server, every member throws.

/// <summary>A browser object. Each member of a subclass becomes the same member in camelCase.</summary>
public abstract class DomObject
{
    private protected static Exception Browser() => ClientCode.NotTranslated();
}

public class DomElement : DomObject
{
    public string Id => throw Browser();
    public double ClientWidth => throw Browser();
    public double ClientHeight => throw Browser();
    public DomStringMap Dataset => throw Browser();
    public DomElement? Closest(string selector) => throw Browser();
    public void Focus() => throw Browser();
}

/// <summary>An element's <c>data-</c> attributes: <c>Dataset["town"]</c> becomes <c>.dataset["town"]</c>.</summary>
public sealed class DomStringMap : DomObject
{
    public string? this[string key] => throw Browser();
}

public class DomEvent : DomObject
{
    public DomElement Target => throw Browser();
    public DomElement CurrentTarget => throw Browser();
    public void PreventDefault() => throw Browser();
    public void StopPropagation() => throw Browser();
}

public class MouseEvent : DomEvent
{
    public double ClientX => throw Browser();
    public double ClientY => throw Browser();
    public int Button => throw Browser();
    public bool ShiftKey => throw Browser();
    public bool CtrlKey => throw Browser();
    public bool AltKey => throw Browser();
    public bool MetaKey => throw Browser();
}

public sealed class PointerEvent : MouseEvent
{
    public int PointerId => throw Browser();
}

public sealed class WheelEvent : MouseEvent
{
    public double DeltaX => throw Browser();
    public double DeltaY => throw Browser();
}

public sealed class KeyboardEvent : DomEvent
{
    public string Key => throw Browser();
    public bool ShiftKey => throw Browser();
    public bool CtrlKey => throw Browser();
    public bool MetaKey => throw Browser();
}

/// <summary>An event name with the type of its event object, so that a handler gets typed members.</summary>
public sealed record EventName<TEvent>(string Name) where TEvent : DomEvent
{
    public override string ToString() => Name;
}

/// <summary>Common events. Declare others with <c>new EventName&lt;TEvent&gt;("name")</c>.</summary>
public static class Events
{
    public static readonly EventName<MouseEvent> Click = new("click");
    public static readonly EventName<MouseEvent> DoubleClick = new("dblclick");
    public static readonly EventName<PointerEvent> PointerDown = new("pointerdown");
    public static readonly EventName<PointerEvent> PointerMove = new("pointermove");
    public static readonly EventName<PointerEvent> PointerUp = new("pointerup");
    public static readonly EventName<WheelEvent> Wheel = new("wheel");
    public static readonly EventName<KeyboardEvent> KeyDown = new("keydown");
    public static readonly EventName<KeyboardEvent> KeyUp = new("keyup");
    public static readonly EventName<DomEvent> Input = new("input");
    public static readonly EventName<DomEvent> Change = new("change");
    public static readonly EventName<DomEvent> Submit = new("submit");
}

/// <summary>
/// Inline styles that follow signals. A translated lambda that returns one becomes a Datastar style object, so
/// <c>new() { Opacity = 0.5 }</c> becomes <c>{opacity: 0.5}</c>. Datastar writes each property in kebab-case.
/// </summary>
public sealed class CssStyle
{
    public object? Transform { get; init; }
    public object? Opacity { get; init; }
    public object? Display { get; init; }
    public object? Width { get; init; }
    public object? Height { get; init; }
    public object? Left { get; init; }
    public object? Top { get; init; }
    public object? Color { get; init; }
    public object? BackgroundColor { get; init; }
    public object? Cursor { get; init; }
    public object? PointerEvents { get; init; }
}
