#:package Microsoft.CodeAnalysis.CSharp@5.12.0

using System.Diagnostics;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var root = Directory.GetCurrentDirectory();
var settings = XElement.Load("Inlay.xml");
var solution = XElement.Load(settings.Attribute("solution")!.Value);
var projects = solution.Elements("Project").Select(p => Path.GetFullPath(p.Attribute("Path")!.Value)).ToArray();
var owner = Path.GetFullPath(settings.Attribute("project")!.Value);
var name = Path.GetFileNameWithoutExtension(owner);
var files = projects.SelectMany(p => Directory.EnumerateFiles(Path.GetDirectoryName(p)!, "*.cs", SearchOption.AllDirectories))
    .Where(p => !Path.GetRelativePath(root, p).Split(Path.DirectorySeparatorChar).Any(d => d is "bin" or "obj"))
    .Where(p => p.EndsWith(".test.cs") || p.EndsWith(".spec.cs") || p.EndsWith(".contract.cs"))
    .Distinct().Order().ToArray();

if (args is ["inspect", ..])
{
    var terms = args.Skip(1).SelectMany(arg => arg.Split('.', StringSplitOptions.RemoveEmptyEntries)).ToArray();
    if (terms.Length > 1 && terms[0] == name) terms = terms[1..];
    var count = 0;
    foreach (var file in files)
    {
        var subject = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(file));
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
        foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var labels = method.AttributeLists.SelectMany(a => a.Attributes).Select(a => a.Name.ToString()).ToArray();
            var kind = file.EndsWith(".contract.cs") ? "contract" : labels.Contains("ForAll") ? "property"
                : labels.Any(a => a is "Test" or "Theory" or "Fact") ? "example" : null;
            if (kind == null) continue;
            var title = $"{subject}.{method.Identifier.ValueText}";
            if (terms.Length > 0 && !title.Contains(terms[0], StringComparison.OrdinalIgnoreCase)) continue;
            var identifiers = method.DescendantNodes().OfType<SimpleNameSyntax>().Select(n => n.Identifier.ValueText).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!terms.Skip(1).All(term => identifiers.Contains(term) || title.Contains(term, StringComparison.OrdinalIgnoreCase))) continue;
            Console.WriteLine($"{kind,-10} {title}  {Path.GetRelativePath(root, file)}:{method.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");
            count++;
        }
    }
    return count == 0 ? 1 : 0;
}

if (args is not (["test"] or ["generate"] or ["verify"]))
{
    Console.Error.WriteLine("Use generate, test, verify or inspect [subject] [method].");
    return 2;
}

var output = Path.Combine(root, "obj", "inlay");
Directory.CreateDirectory(output);
var runners = new List<string>();
XElement Item(string type, string path) => new(type, new XAttribute("Include", Path.GetFullPath(path)));
var generator = Item("ProjectReference", settings.Attribute("generator")!.Value);
generator.SetAttributeValue("OutputItemType", "Analyzer");
generator.SetAttributeValue("ReferenceOutputAssembly", "true");
var version = XElement.Load(owner).Descendants("PackageReference").Single(p => (string?)p.Attribute("Include") == "Inlay.Build").Attribute("Version")!.Value;
var source = Item("ProjectReference", owner);
source.SetAttributeValue("ReferenceOutputAssembly", "false");
var common = new XElement("ItemGroup", settings.Elements("FrameworkReference"));
var shared = new XElement("Import", new XAttribute("Project", Path.GetFullPath(settings.Attribute("resources")!.Value)));
var extra = new XElement("ItemGroup", settings.Elements("Reference").Select(r => Item("ProjectReference", r.Value)),
    settings.Elements("PackageReference"), settings.Elements("Support").Select(s => Item("Compile", s.Value)),
    new XElement("Using", new XAttribute("Include", "Xunit")));
var companions = new XElement("ItemGroup", source, settings.Element("Companion")!.Elements("PackageReference"),
    new[] { "Build", "CsCheck", "Compilation", "Static" }.Select(id => new XElement("PackageReference",
        new XAttribute("Include", "Inlay." + id), new XAttribute("Version", version), new XAttribute("PrivateAssets", "all"))));
Generate("Tests", "spec", extra, common, new XElement("ItemGroup", Item("ProjectReference", owner), generator));
Generate("Contracts", "contract", common, new XElement("ItemGroup", Item("ProjectReference", owner), generator));
Generate("Tests.Inlay", "test", shared, companions,
    new XElement("Target", new XAttribute("Name", "SeparateConsumerSources"), new XAttribute("BeforeTargets", "CoreCompile"),
        new XElement("ItemGroup", new XElement("Compile", new XAttribute("Remove", string.Join(";", files.Where(p => !p.EndsWith(".test.cs"))))))));

void Generate(string suffix, string kind, params XElement[] items)
{
    var assembly = $"{name}.{suffix}";
    var folder = Path.Combine(output, assembly);
    Directory.CreateDirectory(folder);
    var path = Path.Combine(folder, assembly + ".csproj");
    var inputs = files.Where(p => p.EndsWith($".{kind}.cs")).ToArray();
    if (inputs.Length == 0) throw new InvalidOperationException($"No {kind} files found");
    var properties = new XElement("PropertyGroup", new XElement("EnableDefaultCompileItems", false),
        new XElement("IsPackable", false), new XElement("OutputType", kind == "contract" ? "Library" : "Exe"));
    if (kind == "test")
    {
        if (inputs.Any(p => !p.StartsWith(Path.GetDirectoryName(owner)! + Path.DirectorySeparatorChar)))
            throw new InvalidOperationException("A companion requires its own source assembly.");
        properties.Add(new XElement("InlayProject", owner), new XElement("TUnitReflectionScanner", true),
            new XElement("EnableTUnitSourceGeneration", false),
            new XElement("StartupObject", assembly + ".MicrosoftTestingPlatformEntryPoint"));
    }
    var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, items);
    if (kind != "test") project.Add(new XElement("ItemGroup", inputs.Select(p => Item("Compile", p))));
    Save(project, path);
    runners.Add(path);
}

void Save(XElement xml, string path)
{
    var content = xml.ToString();
    if (!File.Exists(path) || File.ReadAllText(path) != content) File.WriteAllText(path, content);
}

var generated = Path.Combine(output, "Verification.slnx");
Save(new XElement("Solution", projects.Concat(runners).Select(p =>
    new XElement("Project", new XAttribute("Path", Path.GetRelativePath(output, p).Replace('\\', '/'))))), generated);
if (args[0] == "generate") return 0;
if (args[0] == "verify") return Run("build", runners.Last(), "-c", "Release", "-p:VerifyOnBuild=true");
var status = Run("build", generated, "-c", "Release");
if (status != 0) return status;
return Run("test", "--solution", generated, "-c", "Release", "--no-build");

int Run(params string[] arguments)
{
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    process.WaitForExit();
    return process.ExitCode;
}
