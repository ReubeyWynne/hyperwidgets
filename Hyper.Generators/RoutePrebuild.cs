// This entry point runs in an MSBuild subprocess, never inside the compiler.
#pragma warning disable RS1035

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

internal static class RoutePrebuild
{
    private const string MapHintName = "Hyper.GeneratedRoutes.g.cs";

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: dotnet Hyper.Generators.dll <input manifest> <generated map>");
            return 1;
        }

        try
        {
            return Generate(args[0], args[1]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
                                          or InvalidDataException or BadImageFormatException)
        {
            Console.Error.WriteLine($"Hyper route prebuild : error HWRBUILD: {exception.Message}");
            return 1;
        }
    }

    private static int Generate(string manifest, string output)
    {
        var lines = File.ReadAllLines(manifest);
        var switches = lines.Where(static line => line.StartsWith("A|", StringComparison.Ordinal))
            .Select(static line => line[2..]);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var options = CSharpCommandLineParser.Default.Parse(switches, Environment.CurrentDirectory, sdkDirectory: null);
        // The compiler parser only reads switches. MSBuild provides the resolved sources and references separately.
        if (ReportDiagnostics(options.Errors.Where(static diagnostic => diagnostic.Id != "CS2008")))
            return 1;

        var trees = new List<SyntaxTree>();
        var references = new List<MetadataReference>();
        foreach (var line in lines)
        {
            switch (line.AsSpan(0, 2))
            {
                case "S|":
                    var path = line[2..];
                    using (var stream = File.OpenRead(path))
                        trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(stream, options.Encoding), options.ParseOptions, path));
                    break;
                case "R|":
                    references.Add(ReadReference(line));
                    break;
                case "M|":
                    references.Add(MetadataReference.CreateFromFile(line[2..], MetadataReferenceProperties.Module));
                    break;
                case "A|":
                case "T|":
                    break;
                default:
                    throw new InvalidDataException($"Unexpected route input: {line}");
            }
        }

        var compilation = CSharpCompilation.Create(options.CompilationName, trees, references, options.CompilationOptions);
        var lifecycleDiagnostics = new List<Diagnostic>();
        var pages = PageRoutes.Generate(compilation, lifecycleDiagnostics.Add);
        if (ReportDiagnostics(lifecycleDiagnostics)) return 1;
        if (pages.Length > 0)
            compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(pages, options.ParseOptions));

        var result = CSharpGeneratorDriver.Create([new RouteGenerator(emitEndpoints: true).AsSourceGenerator()],
                parseOptions: options.ParseOptions)
            .RunGenerators(compilation)
            .GetRunResult();
        var generator = result.Results[0];
        if (ReportDiagnostics(result.Diagnostics) || generator.Exception is not null)
            return 1;

        var map = generator.GeneratedSources.FirstOrDefault(static source => source.HintName == MapHintName);
        var text = map.SourceText;
        if (pages.Length > 0 && text is not null)
        {
            // The next compiler pass must see the generated page records as ordinary source so RDG can bind them.
            var routes = text.ToString().Replace("namespace Hyper.Generated;", "namespace Hyper.Generated\n{", StringComparison.Ordinal);
            text = SourceText.From(routes + "\n}\n" + pages, Encoding.UTF8);
        }
        WriteMap(output, text);
        return 0;
    }

    private static PortableExecutableReference ReadReference(string line)
    {
        // R|EmbedInteropTypes|Aliases|FullPath. The path can contain a pipe on Unix.
        var embedEnd = line.IndexOf('|', 2);
        var aliasEnd = embedEnd < 0 ? -1 : line.IndexOf('|', embedEnd + 1);
        if (aliasEnd < 0)
            throw new InvalidDataException($"Invalid reference in the route manifest: {line}");

        var embed = bool.TryParse(line.AsSpan(2, embedEnd - 2), out var value) && value;
        var aliasLength = aliasEnd - embedEnd - 1;
        var aliases = aliasLength == 0
            ? ImmutableArray<string>.Empty
            : ImmutableArray.Create(line.Substring(embedEnd + 1, aliasLength)
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        var properties = new MetadataReferenceProperties(aliases: aliases, embedInteropTypes: embed);
        return MetadataReference.CreateFromFile(line[(aliasEnd + 1)..], properties);
    }

    private static bool ReportDiagnostics(IEnumerable<Diagnostic> diagnostics)
    {
        var failed = false;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
                Console.Error.WriteLine(diagnostic);
            failed |= diagnostic.Severity == DiagnosticSeverity.Error;
        }
        return failed;
    }

    private static void WriteMap(string output, SourceText? map)
    {
        var temporary = output + ".tmp";
        try
        {
            using (var writer = new StreamWriter(temporary))
                map?.Write(writer);
            File.Move(temporary, output, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
