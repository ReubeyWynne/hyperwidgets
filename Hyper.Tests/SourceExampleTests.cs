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
    public void Every_code_line_of_an_excerpt_appears_in_its_source_file(string id)
    {
        var example = SourceExamples.All.Single(e => e.Id == id);
        var path = Path.Combine(RepositoryRoot(), example.File);
        var fileLines = File.ReadAllLines(path).Select(l => l.Trim()).ToHashSet();

        var missing = example.Code.ReplaceLineEndings("\n").Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal))
            .Where(l => !fileLines.Contains(l))
            .ToList();

        Assert.True(missing.Count == 0, $"{id} has lines that are not in {example.File}:\n" + string.Join("\n", missing));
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
