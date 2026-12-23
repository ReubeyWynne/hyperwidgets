namespace Hyper;

/// <summary>
/// An HTML invoker command: a button's <c>command</c> and <c>commandfor</c> attributes. The browser runs it without
/// script, for example to open a dialog or toggle a popover. The target is the key of the dialog or popover, which
/// is its element id.
/// </summary>
public readonly record struct Command
{
    // The target goes into an attribute, which the element escapes, so it needs no other check. It may be data from a
    // compiled template, such as the key of one row's dialog.
    private Command(string name, Key target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Name = name;
        Target = target;
    }

    /// <summary>The value of the <c>command</c> attribute, such as <c>show-modal</c>.</summary>
    public string Name { get; }

    /// <summary>The key of the element that the command acts on.</summary>
    public Key Target { get; }

    /// <summary>Opens a dialog as a modal, in the top layer, with the rest of the page inert.</summary>
    public static Command ShowModal(Key dialogKey) => new("show-modal", dialogKey);

    /// <summary>Closes a dialog.</summary>
    public static Command Close(Key dialogKey) => new("close", dialogKey);

    /// <summary>Asks a dialog to close. Its <c>cancel</c> event fires first, so the close can be refused.</summary>
    public static Command RequestClose(Key dialogKey) => new("request-close", dialogKey);

    public static Command TogglePopover(Key popoverKey) => new("toggle-popover", popoverKey);
    public static Command ShowPopover(Key popoverKey) => new("show-popover", popoverKey);
    public static Command HidePopover(Key popoverKey) => new("hide-popover", popoverKey);

    /// <summary>
    /// The command as a script, for <see cref="Patch.Run"/>. As with a button's command, one that has nothing to do is
    /// ignored. The methods throw for some of those cases, so the script checks the state first.
    /// </summary>
    internal string Script()
    {
        var call = Name switch
        {
            "show-modal" => "if (!el.open) el.showModal()",
            "close" => "el.close()",
            "request-close" => "if (el.open) el.requestClose()",
            "toggle-popover" => "el.togglePopover()",
            "show-popover" => "if (!el.matches(':popover-open')) el.showPopover()",
            "hide-popover" => "if (el.matches(':popover-open')) el.hidePopover()",
            _ => throw new InvalidOperationException($"The command '{Name}' has no script."),
        };
        return $"((el) => {{ if (el) {{ {call} }} }})(document.getElementById({ClientJson.String(Target.Value)}))";
    }
}

/// <summary>How a popover closes. Auto popovers close when the user clicks outside or presses Escape, and close each other.</summary>
public enum PopoverMode { Auto, Manual, Hint }

/// <summary>How a dialog may be closed by the user, the <c>closedby</c> attribute.</summary>
public enum DialogClosedBy
{
    /// <summary>Escape, a click on the backdrop, or a close command.</summary>
    Any,
    /// <summary>Escape or a close command.</summary>
    CloseRequest,
    /// <summary>Only a close command or the app.</summary>
    None,
}
