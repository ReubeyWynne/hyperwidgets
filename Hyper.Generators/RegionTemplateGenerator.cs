using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

/// <summary>
/// Compiles the methods of a region that carry <c>[Template]</c>. The generator records the method's widget tree
/// like a component's <c>Build</c>, adds a small component type to the region for it, and intercepts the calls to the
/// method so that they return that component. It also reports region methods that build a widget without the attribute.
/// </summary>
[Generator]
public sealed class RegionTemplateGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor NotTemplated = new(
        id: "HW0005",
        title: "Region method builds its widget on every request",
        messageFormat: "{0} builds a widget on every request. Add [Template] to compile it into a template.",
        category: "Hyper",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    private static readonly SymbolDisplayFormat Fq = SymbolDisplayFormat.FullyQualifiedFormat;

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var methods = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is MethodDeclarationSyntax { Parent: RecordDeclarationSyntax },
                static (ctx, ct) => AnalyzeMethod(ctx, ct))
            .Where(static r => r is not null)
            .Collect();

        var sites = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax,
                static (ctx, ct) => AnalyzeSite(ctx, ct))
            .Where(static s => s is not null)
            .Collect();

        context.RegisterSourceOutput(methods.Combine(sites), static (spc, pair) => Emit(spc, pair.Left!, pair.Right!));
    }

    /// <summary>What the generator learned about one method. Only plain values, so that incremental caching works.</summary>
    private sealed record MethodResult(
        string MethodId, string Name, string? Source, string? CompiledName, string? Receiver, string? Parameters, string? Arguments, string? ReturnType,
        string? Reason, bool Report, string FilePath, TextSpan Span, LinePositionSpan LineSpan);

    private sealed record Site(string MethodId, string SortKey, string Attribute);

    private static MethodResult? AnalyzeMethod(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var decl = (MethodDeclarationSyntax)ctx.Node;
        if (ctx.SemanticModel.GetDeclaredSymbol(decl, ct) is not IMethodSymbol method) return null;
        var type = method.ContainingType;
        if (!TemplateGenerator.Types.DerivesFrom(type, "Hyper.Region") || !TemplateGenerator.Types.IsWidget(method.ReturnType)) return null;
        if (method.IsOverride || method.IsAbstract || method.MethodKind != MethodKind.Ordinary) return null;

        var attributes = method.GetAttributes().Select(a => a.AttributeClass?.ToDisplayString()).ToList();
        var templated = attributes.Contains("Hyper.TemplateAttribute");
        var span = decl.Identifier.Span;
        var lineSpan = decl.SyntaxTree.GetLineSpan(span, ct).Span;
        var id = method.OriginalDefinition.ToDisplayString();

        MethodResult Result(string? source, string? reason, bool report, string? compiled = null, string? parameters = null, string? arguments = null) =>
            new(id, method.Name, source, compiled, type.ToDisplayString(Fq), parameters, arguments, method.ReturnType.ToDisplayString(Fq),
                reason, report, decl.SyntaxTree.FilePath, span, lineSpan);

        if (!templated)
        {
            // A load or a command runs from generated routes, which call the method directly, so it can't be intercepted.
            var routed = attributes.Contains("Hyper.LoadAttribute") || attributes.Contains("Hyper.CommandAttribute");
            return routed ? null : Result(null, null, report: true);
        }

        MethodResult Skip(string reason) => Result(null, reason, report: false);
        if (type.ContainingType is not null) return Skip("nested types aren't supported.");
        if (type.IsGenericType || method.IsGenericMethod) return Skip("generic regions and methods aren't supported.");
        if (method.IsStatic) return Skip("only instance methods are supported.");
        if (method.ReturnType.ToDisplayString() != "Hyper.Widget") return Skip("the return type must be Widget.");
        if (method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams || p.Type.IsRefLikeType))
            return Skip("parameters can't be ref, out, in, params or ref structs.");

        var analyzer = new TemplateGenerator.Analyzer(ctx.SemanticModel, ct);
        string marked;
        if (decl.ExpressionBody is { } arrow) marked = analyzer.Rewrite(arrow.Expression);
        else if (decl.Body is { } body) marked = analyzer.RewriteBody(body.Statements);
        else return Skip("the method has no body.");
        analyzer.FailIfUnbounded();
        if (analyzer.Failure is { } failure) return Skip(failure);
        var lambdas = decl.DescendantNodes().OfType<ArgumentSyntax>().Count(a => ClientTranslator.IsClientLambdaArgument(ctx.SemanticModel, a, ct));
        if (lambdas != analyzer.TranslatedLambdas)
            return Skip("a translated lambda is inside a hole, such as a collection spread, so the template can't translate it.");

        var compiled = CompiledName(method);
        var parameters = string.Join(", ", method.Parameters.Select(p => $"{p.Type.ToDisplayString(Fq)} @{p.Name}"));
        var arguments = string.Join(", ", method.Parameters.Select(p => $"@{p.Name}"));
        var source = EmitMethod(decl, type, compiled, parameters, arguments, RootKey(decl, ctx.SemanticModel, ct), analyzer.Evaluations, analyzer.MarkedLocals, marked);
        return Result(source, null, report: false, compiled, parameters, arguments);
    }

    /// <summary>
    /// The <c>key:</c> argument of the widget that the method returns, when the method returns one widget call directly and
    /// the key doesn't use a local variable. A patch needs the key of the widget that it carries, and the compiled
    /// component takes its key from the same expression.
    /// </summary>
    private static string? RootKey(MethodDeclarationSyntax decl, SemanticModel model, CancellationToken ct)
    {
        ExpressionSyntax? root = decl.ExpressionBody?.Expression;
        if (root is null && decl.Body is { } body
            && body.Statements.LastOrDefault() is ReturnStatementSyntax { Expression: { } returned }
            && body.Statements.Take(body.Statements.Count - 1).All(s => s is LocalDeclarationStatementSyntax))
            root = returned;
        while (root is ParenthesizedExpressionSyntax p) root = p.Expression;

        var argument = root switch
        {
            InvocationExpressionSyntax call => call.ArgumentList.Arguments,
            BaseObjectCreationExpressionSyntax creation => creation.ArgumentList?.Arguments ?? default,
            _ => default,
        };
        var key = argument.FirstOrDefault(a => a.NameColon?.Name.Identifier.Text == "key")?.Expression;
        if (key is null) return null;
        var usesLocal = key.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Any(id => model.GetSymbolInfo(id, ct).Symbol is ILocalSymbol);
        return usesLocal ? null : key.ToString();
    }

    /// <summary>A name that stays the same between builds and differs between overloads.</summary>
    private static string CompiledName(IMethodSymbol method)
    {
        var hash = 17;
        foreach (var c in method.OriginalDefinition.ToDisplayString()) hash = unchecked(hash * 31 + c);
        return $"{method.Name}_{(uint)hash:x8}";
    }

    private static Site? AnalyzeSite(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var invocation = (InvocationExpressionSyntax)ctx.Node;
        if (ctx.SemanticModel.GetSymbolInfo(invocation, ct).Symbol is not IMethodSymbol method) return null;
        if (!method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Hyper.TemplateAttribute")) return null;
        if (ctx.SemanticModel.GetInterceptableLocation(invocation, ct) is not { } location) return null;
        return new Site(
            method.OriginalDefinition.ToDisplayString(),
            $"{invocation.SyntaxTree.FilePath}:{invocation.SpanStart:D8}",
            location.GetInterceptsLocationAttributeSyntax());
    }

    private static void Emit(SourceProductionContext spc, ImmutableArray<MethodResult?> methods, ImmutableArray<Site?> sites)
    {
        foreach (var method in methods)
        {
            if (method is null) continue;
            if (method.Source is not null)
                spc.AddSource($"{method.Receiver!.Replace("global::", "")}.{method.CompiledName}.Template.g.cs", SourceText.From(method.Source, Encoding.UTF8));
            var location = Location.Create(method.FilePath, method.Span, method.LineSpan);
            if (method.Reason is not null)
                spc.ReportDiagnostic(Diagnostic.Create(TemplateGenerator.NotCompiled, location, method.Name, method.Reason));
            else if (method.Report)
                spc.ReportDiagnostic(Diagnostic.Create(NotTemplated, location, method.Name));
        }

        var compiled = methods.Where(m => m?.Source is not null).ToDictionary(m => m!.MethodId, m => m!);
        var interceptors = new StringBuilder();
        var n = 0;
        foreach (var site in sites.Where(s => s is not null && compiled.ContainsKey(s.MethodId)).OrderBy(s => s!.SortKey, StringComparer.Ordinal))
        {
            var method = compiled[site!.MethodId];
            var parameters = method.Parameters!.Length == 0 ? "" : ", " + method.Parameters;
            interceptors.Append("        ").AppendLine(site.Attribute.Trim());
            interceptors.Append("        public static ").Append(method.ReturnType).Append(" Intercept").Append(n++)
                .Append("(this ").Append(method.Receiver).Append(" @this").Append(parameters).AppendLine(")");
            interceptors.Append("            => @this.__Compiled_").Append(method.CompiledName).Append('(').Append(method.Arguments).AppendLine(");");
            interceptors.AppendLine();
        }
        if (n == 0) return;

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable disable");
        sb.AppendLine("#pragma warning disable");
        sb.AppendLine();
        sb.AppendLine("namespace System.Runtime.CompilerServices");
        sb.AppendLine("{");
        sb.AppendLine("    [global::System.AttributeUsage(global::System.AttributeTargets.Method, AllowMultiple = true)]");
        sb.AppendLine("    file sealed class InterceptsLocationAttribute(int version, string data) : global::System.Attribute;");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("namespace Hyper.Generated");
        sb.AppendLine("{");
        sb.AppendLine("    file static class RegionTemplateInterceptors");
        sb.AppendLine("    {");
        sb.Append(interceptors);
        sb.AppendLine("    }");
        sb.AppendLine("}");
        spc.AddSource("Hyper.RegionTemplateInterceptors.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
    }

    private static string EmitMethod(
        MethodDeclarationSyntax decl, INamedTypeSymbol type, string compiled, string parameters, string arguments, string? key,
        IReadOnlyList<string> evaluations, IReadOnlyList<string> markedLocals, string marked)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable disable");
        sb.AppendLine("#pragma warning disable");

        var usings = decl.SyntaxTree.GetCompilationUnitRoot().Usings.Select(u => u.ToString())
            .Concat(decl.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().SelectMany(n => n.Usings).Select(u => u.ToString()))
            .Distinct();
        foreach (var u in usings) sb.AppendLine(u);
        sb.AppendLine();

        if (!type.ContainingNamespace.IsGlobalNamespace)
            sb.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(";").AppendLine();

        var extra = parameters.Length == 0 ? "" : ", " + parameters;
        var forward = arguments.Length == 0 ? "" : ", " + arguments;
        var owner = $"global::{type.ToDisplayString()}";
        sb.Append("partial record ").AppendLine(type.Name);
        sb.AppendLine("{");
        sb.Append("    internal global::Hyper.Widget __Compiled_").Append(compiled).Append('(').Append(parameters).Append(") => new __Template_")
            .Append(compiled).Append("(this").Append(forward).AppendLine(");");
        sb.AppendLine();
        sb.Append("    internal void __Evaluate_").Append(compiled).Append("(global::Hyper.TemplateValues __v").Append(extra).AppendLine(")");
        sb.AppendLine("    {");
        foreach (var line in evaluations) sb.Append("        ").AppendLine(line);
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.Append("    internal global::Hyper.Widget __Marked_").Append(compiled).Append("(global::Hyper.TemplateMarkers __m").Append(extra).Append(')');
        if (markedLocals.Count == 0)
        {
            sb.AppendLine(" =>");
            sb.Append("        ").Append(marked).AppendLine(";");
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine("    {");
            foreach (var line in markedLocals) sb.Append("        ").AppendLine(line);
            sb.Append("        return ").Append(marked).AppendLine(";");
            sb.AppendLine("    }");
        }
        sb.AppendLine();
        if (key is not null)
        {
            sb.Append("    internal global::Hyper.Key? __Key_").Append(compiled).Append('(').Append(parameters).Append(") => ").Append(key).AppendLine(";");
            sb.AppendLine();
        }
        sb.Append("    private sealed record __Template_").Append(compiled).Append('(').Append(owner).Append(" __Owner").Append(extra)
            .AppendLine(") : global::Hyper.Component, global::Hyper.ITemplated");
        sb.AppendLine("    {");
        if (key is not null)
            sb.Append("        public override global::Hyper.Key? Key => __Owner.__Key_").Append(compiled).Append('(').Append(arguments).AppendLine(");");
        sb.Append("        protected override global::Hyper.Widget Build() => __Owner.").Append(decl.Identifier.Text).Append('(').Append(arguments).AppendLine(");");
        sb.Append("        void global::Hyper.ITemplated.Evaluate(global::Hyper.TemplateValues __v) => __Owner.__Evaluate_").Append(compiled)
            .Append("(__v").Append(forward).AppendLine(");");
        sb.Append("        global::Hyper.Widget global::Hyper.ITemplated.BuildMarked(global::Hyper.TemplateMarkers __m) => __Owner.__Marked_").Append(compiled)
            .Append("(__m").Append(forward).AppendLine(");");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
