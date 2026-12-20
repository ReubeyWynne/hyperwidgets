using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hyper.Tests;

public sealed class PublicApiTests
{
    [Fact]
    public void ExportedSignaturesMatchTheBaseline()
    {
        var path = Path.Combine(Repo.Root, "docs", "hyper-api.md");
        const string separator = "## Generated application API";
        var baseline = File.ReadAllText(path).ReplaceLineEndings("\n");
        var expected = baseline[..baseline.IndexOf(separator, StringComparison.Ordinal)];
        var actual = Generate(typeof(Widget).Assembly, "Hyper");
        if (Environment.GetEnvironmentVariable("UPDATE_PUBLIC_API") == "1")
            File.WriteAllText(path, actual + baseline[expected.Length..]);
        else
            Assert.Equal(expected, actual);
    }

    [Fact]
    public void KitSignaturesMatchTheBaseline()
    {
        var path = Path.Combine(Repo.Root, "docs", "hyper-ui-api.md");
        var actual = Generate(typeof(Hyper.UI.Kit).Assembly, "Hyper.UI");
        if (Environment.GetEnvironmentVariable("UPDATE_PUBLIC_API") == "1")
            File.WriteAllText(path, actual);
        else
            Assert.Equal(File.ReadAllText(path).ReplaceLineEndings("\n"), actual);
    }

    private static string Generate(System.Reflection.Assembly source, string name)
    {
        var assemblyPath = source.Location;
        var assemblyFile = Path.GetFileName(assemblyPath);
        var reference = MetadataReference.CreateFromFile(assemblyPath);
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var compilation = CSharpCompilation.Create(name + "ApiBaseline",
            references: paths.Where(p => Path.GetFileName(p) != assemblyFile)
                .Select(p => MetadataReference.CreateFromFile(p)).Append(reference),
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, metadataImportOptions: MetadataImportOptions.All));
        var assembly = (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(reference)!;
        var types = NamespaceTypes(assembly.GlobalNamespace).Where(IsVisible)
            .OrderBy(t => t.ToDisplayString(), StringComparer.Ordinal)
            .Select(t => (Type: t, Members: t.GetMembers()
                .Where(m => m is not INamedTypeSymbol && IsVisible(m))
                .Where(m => m is not IMethodSymbol method || method.AssociatedSymbol is null)
                .OrderBy(m => m is IMethodSymbol { MethodKind: MethodKind.Constructor } ? 0 : m is IFieldSymbol ? 1 : m is IPropertySymbol ? 2 : 3)
                .ThenBy(m => m.Name, StringComparer.Ordinal)
                .ThenBy(m => m.ToDisplayString(memberFormat), StringComparer.Ordinal).ToArray()))
            .ToArray();

        var text = new StringBuilder();
        text.AppendLine($"# {name} API baseline").AppendLine();
        text.AppendLine($"Public and protected signatures in the Release build of `{assemblyFile}` for `net11.0`. Includes {types.Length} types and {types.Sum(t => t.Members.Length)} declared members, including compiler-generated record members. Inherited members appear under their declaring type.").AppendLine();
        text.AppendLine("## Type index").AppendLine();
        foreach (var (type, members) in types)
            text.AppendLine($"- [`{TypeHeading(type)}`](#{Anchor(type)}) ({members.Length})");
        foreach (var (type, members) in types)
        {
            text.AppendLine().AppendLine($"<a id=\"{Anchor(type)}\"></a>").AppendLine()
                .AppendLine($"## {TypeHeading(type)}").AppendLine()
                .AppendLine("```csharp").AppendLine(Declaration(type));
            foreach (var member in members)
                text.Append("    ").AppendLine(Signature(type, member));
            text.AppendLine("```");
        }
        return text.AppendLine().ToString().ReplaceLineEndings("\n");
    }

    private static string TypeHeading(INamedTypeSymbol type) =>
        type.ToDisplayString(typeFormat.WithGenericsOptions(SymbolDisplayGenericsOptions.IncludeTypeParameters));

    private static string Signature(INamedTypeSymbol type, ISymbol member)
    {
        if (member is IFieldSymbol field && type.TypeKind == TypeKind.Enum)
            return field.Name + " = " + field.ConstantValue;
        var signature = member.ToDisplayString(memberFormat);
        if (member is IMethodSymbol method)
        {
            foreach (var parameter in method.Parameters.Where(p => p.GetAttributes().Any(a => a.AttributeClass?.Name == "ClientLambdaAttribute")))
            {
                var text = parameter.ToDisplayString(memberFormat);
                signature = signature.Replace(text, "[ClientLambda] " + text, StringComparison.Ordinal);
            }
        }
        return signature;
    }

    private static readonly SymbolDisplayFormat typeFormat = new SymbolDisplayFormat(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);
    private static readonly SymbolDisplayFormat memberFormat = new SymbolDisplayFormat(
        typeQualificationStyle: typeFormat.TypeQualificationStyle,
        genericsOptions: typeFormat.GenericsOptions,
        miscellaneousOptions: typeFormat.MiscellaneousOptions,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers |
            SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeType |
            SymbolDisplayMemberOptions.IncludeExplicitInterface | SymbolDisplayMemberOptions.IncludeRef |
            SymbolDisplayMemberOptions.IncludeConstantValue,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName |
            SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut |
            SymbolDisplayParameterOptions.IncludeExtensionThis);

    private static string Declaration(INamedTypeSymbol t)
    {
        if (t.TypeKind == TypeKind.Delegate)
        {
            var invoke = t.DelegateInvokeMethod!;
            return $"{Access(t)} delegate {invoke.ReturnType.ToDisplayString(typeFormat)} {t.ToDisplayString(typeFormat)}({string.Join(", ", invoke.Parameters.Select(p => p.ToDisplayString(memberFormat)))});";
        }
        var recordStruct = t.IsValueType && t.ContainingNamespace.ToDisplayString() is "Hyper" or "Hyper.UI"
            && t.Name is "Alignment" or "Breakpoint" or "Color" or "Command" or "EdgeInsets" or "Expr" or "FontWeight"
                or "ColumnWidth" or "InputType" or "Length" or "PatchOp" or "Radius" or "SemanticTag" or "Space";
        var kind = t.TypeKind == TypeKind.Enum ? "enum" : t.TypeKind == TypeKind.Interface ? "interface" : (t.IsRecord || recordStruct)
            ? (t.IsValueType ? "record struct" : "record") : t.IsValueType ? "struct" : "class";
        var modifiers = t.IsStatic ? " static" : t.IsAbstract && t.TypeKind == TypeKind.Class ? " abstract"
            : t.IsSealed && t.TypeKind == TypeKind.Class ? " sealed" : t.IsReadOnly ? " readonly" : "";
        var bases = t.Interfaces.AsEnumerable();
        if (t.BaseType is { SpecialType: SpecialType.None } baseType && t.TypeKind == TypeKind.Class) bases = bases.Prepend(baseType);
        var baseList = bases.Select(i => i.ToDisplayString(typeFormat)).ToArray();
        var generic = t.ToDisplayString(typeFormat).Split(" where ", 2);
        var attributes = t.GetAttributes().Where(a => a.AttributeClass?.Name is "FlagsAttribute" or "AttributeUsageAttribute").Select(a => "[" + a + "]\n");
        return $"{string.Concat(attributes)}{Access(t)}{modifiers} {kind} {generic[0]}{(baseList.Length > 0 ? " : " + string.Join(", ", baseList) : "")}{(generic.Length > 1 ? " where " + generic[1] : "")}";
    }
    private static string Access(ISymbol s) => s.DeclaredAccessibility switch
    {
        Accessibility.Public => "public",
        Accessibility.Protected => "protected",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => throw new ArgumentException(s.Name),
    };
    private static string Anchor(INamedTypeSymbol t) => t.ToDisplayString().Split('<')[0].Replace('.', '-').ToLowerInvariant() + (t.Arity > 0 ? "-" + t.Arity : "");
    private static bool IsVisible(ISymbol s) => s.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;
    private static IEnumerable<INamedTypeSymbol> NamespaceTypes(INamespaceSymbol ns)
    {
        foreach (var t in ns.GetTypeMembers().Where(IsVisible).SelectMany(WithNested)) yield return t;
        foreach (var t in ns.GetNamespaceMembers().SelectMany(NamespaceTypes)) yield return t;
    }
    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type) =>
        new[] { type }.Concat(type.GetTypeMembers().Where(IsVisible).SelectMany(WithNested));
}
