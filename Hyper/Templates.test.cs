using Inlay;
using TUnit.Core;

namespace Hyper;

public class TemplateValuesTests
{
    [Test, ForAll]
    public bool ResetReleasesAllReferences(byte index)
    {
        var values = new TemplateValues();
        values.Key(true);
        values.Str(0, "first");
        values.Str(1 + index, "last");
        values.Reset();
        return values.Count == 0 && values.Keys.Count == 0 && values.Holes.All(value => value is null);
    }

    [Test, ForAll]
    public bool ReuseMatchesFreshStorage(byte gap, string text)
    {
        var reused = new TemplateValues();
        reused.Key(true);
        reused.Str(0, "previous");
        reused.ExpandsOfHoles(default!);
        reused.Reset();

        var fresh = new TemplateValues();
        Write(reused);
        Write(fresh);
        return reused.Count == gap + 2 && reused.Keys.SequenceEqual(fresh.Keys)
            && reused.Holes.Take(reused.Count).SequenceEqual(fresh.Holes.Take(fresh.Count))
            && reused.Kinds.Take(reused.Count).SequenceEqual(fresh.Kinds.Take(fresh.Count))
            && reused.ExpandsOfHoles(default!).Take(reused.Count)
                .SequenceEqual(fresh.ExpandsOfHoles(default!).Take(fresh.Count));

        void Write(TemplateValues values)
        {
            values.Key(false);
            values.Str(gap + 1, text);
            values.List(0, Array.Empty<Widget?>());
        }
    }
}
