using TUnit.Core;

namespace Hyper;

public class PatchTests
{
    [Test, global::Inlay.Property(Iterations = 200)]
    public void CombiningPatchesKeepsTheLastExplicitEventId(byte[] flags)
    {
        var patches = new List<Patch>();
        string? expected = null;
        foreach (var flag in flags)
        {
            var patch = Patch.Remove(new Key("row"));
            if ((flag & 1) != 0)
            {
                expected = $"event-{patches.Count}";
                patch = patch.WithId(expected);
            }
            patches.Add(patch);
        }

        var combined = Patch.Combine(patches);
        var folded = patches.Aggregate(Patch.None, (left, right) => left + right);
        if (combined.EventId != expected || folded.EventId != expected)
            throw new InvalidOperationException("Patch composition changed the event ID.");

        if (combined.IsEmpty != (flags.Length == 0) || folded.IsEmpty != combined.IsEmpty)
            throw new InvalidOperationException("Patch composition changed whether the patch contains removals.");
    }
}
