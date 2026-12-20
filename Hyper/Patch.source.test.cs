using CsCheck;
using Inlay;
using TUnit.Core;

namespace Hyper;

public sealed class PatchSequence : IGenerator<Patch[]>
{
    public static Gen<Patch[]> Generate() =>
        Gen.Select(Gen.Bool, Gen.Bool).Array[0, 32].Select(items =>
            items.Select((item, i) =>
            {
                var patch = item.Item1 ? Patch.Remove(new Key($"row-{i}")) : Patch.None;
                return item.Item2 ? patch.WithId($"event-{i}") : patch;
            }).ToArray());
}

public class PatchTests
{
    [Test, ForAll]
    public bool CompositionPreservesOperations([From<PatchSequence>] Patch[] patches) =>
        Patch.Combine(patches).Ops.SequenceEqual(patches.SelectMany(p => p.Ops));

    [Test, ForAll]
    public bool LastExplicitIdWins([From<PatchSequence>] Patch[] patches) =>
        Patch.Combine(patches).EventId == patches.Select(p => p.EventId).LastOrDefault(id => id != null);

    [Test, ForAll]
    public bool FoldingPreservesComposition([From<PatchSequence>] Patch[] patches) =>
        Equivalent(Patch.Combine(patches), patches.Aggregate(Patch.None, (a, b) => a + b));

    [Test, ForAll]
    public bool CompositionIsAssociative([From<PatchSequence>] Patch[] patches)
    {
        var a = Patch.Combine(patches.Take(1));
        var b = Patch.Combine(patches.Skip(1).Take(1));
        var c = Patch.Combine(patches.Skip(2));
        return Equivalent((a + b) + c, a + (b + c));
    }

    [Test, ForAll]
    public bool EmptyPatchIsAnIdentity([From<PatchSequence>] Patch[] patches)
    {
        var patch = Patch.Combine(patches);
        return Equivalent(patch, patch + Patch.None) && Equivalent(patch, Patch.None + patch);
    }

    static bool Equivalent(Patch a, Patch b) =>
        a.IsEmpty == b.IsEmpty && a.EventId == b.EventId && a.Ops.SequenceEqual(b.Ops);
}
