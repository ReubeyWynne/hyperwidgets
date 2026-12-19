using static Hyper.Widgets;

namespace Hyper.UI;

public static partial class Kit
{
    /// <summary>A text field with an optional prefix and suffix.</summary>
    public static Widget FieldAffix(Widget field, string? prefix = null, string? suffix = null, Key? key = null) =>
        Row(children: [
            prefix is null ? null : Text(prefix).Part("field-prefix").Attr("aria-hidden", "true"),
            Expanded(field.Part("field-input")),
            suffix is null ? null : Text(suffix).Part("field-suffix").Attr("aria-hidden", "true"),
        ], key: key).Class("ui-field-affix").Attr("data-hw", "field-affix");
}
