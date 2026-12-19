using TUnit.Core;

namespace Hyper;

public class TemplateValuesTests
{
    [Test, global::Inlay.Property(Iterations = 200)]
    public void ResetClearsSparseHolesBeforeReuse(byte gap)
    {
        var values = new TemplateValues();
        var last = 16 + gap;
        values.Key(true);
        values.Str(0, "first");
        values.Str(last, "last");
        values.Str(1, "middle");

        if (values.Count != last + 1 || !Equals(values.Holes[0], "first") || !Equals(values.Holes[last], "last"))
            throw new InvalidOperationException("Resizing or writing out of order lost a template value.");

        values.Reset();
        if (values.Count != 0 || values.Keys.Count != 0 || values.Holes.Any(value => value is not null))
            throw new InvalidOperationException("Reset retained data from the previous render.");

        values.List(0, []);
        if (values.Count != 1 || values.Kinds[0] != HoleKind.List)
            throw new InvalidOperationException("The next render reused the previous hole kind.");
    }
}
