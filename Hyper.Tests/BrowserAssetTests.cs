using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.RegularExpressions;

namespace Hyper.Tests;

public sealed class BrowserAssetTests
{
    [Fact]
    public void BrowserAssetsLiveInStylesheetsAndScripts()
    {
        var violations = new List<string>();
        foreach (var project in new[] { "Hyper", "Hyper.UI", "samples" })
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Repo.Root, project), "*.cs", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(Repo.Root, file).Replace('\\', '/');
            if (path.Split('/').Any(p => p is "bin" or "obj" or "node_modules")) continue;
            var source = File.ReadAllText(file);
            if (source.Length < 512) continue;
            var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), cancellationToken: TestContext.Current.CancellationToken);
            foreach (var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<ExpressionSyntax>())
            {
                if (node.Span.Length < 512 || node.Parent is BinaryExpressionSyntax parent && parent.IsKind(SyntaxKind.AddExpression)) continue;
                var value = Literal(node);
                if (value is null || !LooksLikeAsset(value)) continue;
                violations.Add($"{path}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");
            }
        }
        Assert.True(violations.Count == 0, "Move browser code into .css or .js files: " + string.Join(", ", violations));
    }

    private static string? Literal(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax { Token.Value: string text } => text,
        InterpolatedStringExpressionSyntax s => string.Concat(s.Contents.OfType<InterpolatedStringTextSyntax>().Select(t => t.TextToken.ValueText)),
        BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression) => Literal(sum.Left) + Literal(sum.Right),
        ParenthesizedExpressionSyntax nested => Literal(nested.Expression),
        _ => null
    };

    [Fact]
    public void LongBrowserLiteralsAreDistinctFromCSharpFormatItems()
    {
        var padding = new string(' ', 512);
        Assert.True(LooksLikeAsset(padding + ".card { padding: 4px }"));
        Assert.True(LooksLikeAsset(padding + "document.querySelector('dialog').close();"));
        Assert.False(LooksLikeAsset(padding + "target date: {shipDate:d MMMM yyyy}"));
        Assert.False(LooksLikeAsset(".card { padding: 4px }"));
    }

    private static bool LooksLikeAsset(string value) =>
        value.Length >= 512 && Regex.IsMatch(value,
            @"(?:[\w.#*\]\)]\s*\{\s*(?:--[\w-]+|[a-z-]+)\s*:[^{}]+[;}])|(?:@(?:media|supports|container|keyframes)\b)|(?:\b(?:document|window|navigator)\.)|(?:\b(?:const|let)\s+[\w$]+\s*=.*?;)|(?:\bfunction\s*\w*\s*\([^)]*\)\s*\{)",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
