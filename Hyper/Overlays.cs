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
    private Command(string name, string target)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);
        Name = name;
        Target = target;
    }

    /// <summary>The value of the <c>command</c> attribute, such as <c>show-modal</c>.</summary>
    public string Name { get; }

    /// <summary>The key of the element that the command acts on.</summary>
    public string Target { get; }

    /// <summary>Opens a dialog as a modal, in the top layer, with the rest of the page inert.</summary>
    public static Command ShowModal(string dialogKey) => new("show-modal", dialogKey);

    /// <summary>Closes a dialog.</summary>
    public static Command Close(string dialogKey) => new("close", dialogKey);

    /// <summary>Asks a dialog to close. Its <c>cancel</c> event fires first, so the close can be refused.</summary>
    public static Command RequestClose(string dialogKey) => new("request-close", dialogKey);

    public static Command TogglePopover(string popoverKey) => new("toggle-popover", popoverKey);
    public static Command ShowPopover(string popoverKey) => new("show-popover", popoverKey);
    public static Command HidePopover(string popoverKey) => new("hide-popover", popoverKey);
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
