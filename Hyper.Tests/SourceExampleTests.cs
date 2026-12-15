using Site.Docs;

namespace Hyper.Tests;

public sealed class SourceExampleTests
{
    public static TheoryData<string> ExampleIds()
    {
        var data = new TheoryData<string>();
        foreach (var example in SourceExamples.All) data.Add(example.Id);
        return data;
    }

    [Theory]
    [MemberData(nameof(ExampleIds))]
    public void Each_excerpt_matches_a_contiguous_block_of_compiled_source(string id)
    {
        var example = SourceExamples.All.Single(e => e.Id == id);
        var path = Path.Combine(RepositoryRoot(), example.File);
        static string Normalise(string source) =>
            string.Join("\n", source.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()));

        Assert.Contains(Normalise(example.Code), Normalise(File.ReadAllText(path)), StringComparison.Ordinal);
    }

    [Fact]
    public void Excerpt_ids_are_unique()
    {
        Assert.Equal(SourceExamples.All.Count, SourceExamples.All.Select(e => e.Id).Distinct().Count());
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HyperWidgets.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
