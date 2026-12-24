using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

/// <summary>
/// Translates lambdas into Datastar expressions at compile time. For each call that passes a lambda to a parameter
/// marked <c>[ClientLambda]</c>, it emits an interceptor that calls the method's <c>Expr</c> overload with the
/// translated code. Server values in a lambda are read from the lambda's closure on each call and written as JSON.
/// It also implements partial methods marked <c>[DatastarAttribute]</c> and <c>[DatastarAction]</c>.
/// </summary>
[Generator]
public sealed class ClientGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor NotTranslated = new(
        id: "HW0002",
        title: "Lambda can't be translated into a Datastar expression",
        messageFormat: "This lambda can't run in the browser: {0}",
        category: "Hyper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor BadPlugin = new(
        id: "HW0003",
        title: "Datastar plugin declaration isn't valid",
        messageFormat: "{0}",
        category: "Hyper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var sites = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax inv && inv.ArgumentList.Arguments.Any(a => a.Expression is LambdaExpressionSyntax),
                static (ctx, ct) => Site.Analyze(ctx, ct))
            .Where(static s => s is not null)
            .Collect();

        context.RegisterSourceOutput(sites, static (spc, all) => EmitSites(spc, all!));

        var attributes = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Hyper.DatastarAttributeAttribute", static (n, _) => n is MethodDeclarationSyntax, static (ctx, ct) => Plugin.Analyze(ctx, isAction: false, ct));
        var actions = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Hyper.DatastarActionAttribute", static (n, _) => n is MethodDeclarationSyntax, static (ctx, ct) => Plugin.Analyze(ctx, isAction: true, ct));
        context.RegisterSourceOutput(attributes.Collect().Combine(actions.Collect()), static (spc, pair) =>
            EmitPlugins(spc, [.. pair.Left, .. pair.Right]));
    }

    private sealed record Where(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
    {
        public static Where Of(SyntaxNode node) => new(node.SyntaxTree.FilePath, node.Span, node.GetLocation().GetLineSpan().Span);
        public Location Location => Location.Create(FilePath, Span, LineSpan);
    }

    // Call sites

    /// <summary>
    /// One intercepted call. Only strings and other plain values, so that the incremental pipeline can compare them.
    /// </summary>
    private sealed record Site(
        string SortKey,
        string? Attribute,
        string Signature,
        string CallPrefix,
        EquatableArray<SiteArgument> Arguments,
        EquatableArray<Evaluator> Evaluators,
        string? Error,
        Where Location)
    {
        public static Site? Analyze(GeneratorSyntaxContext ctx, CancellationToken ct)
        {
            var invocation = (InvocationExpressionSyntax)ctx.Node;
            var model = ctx.SemanticModel;
            if (ClientTranslator.ResolveClientCall(model, invocation, ct) is not { } method) return null;
            var lambdaArgs = invocation.ArgumentList.Arguments
                .Where(a => a.Expression is LambdaExpressionSyntax && ClientTranslator.IsClientLambdaParameter(ClientTranslator.ParameterFor(method, a)))
                .ToList();
            if (lambdaArgs.Count == 0) return null;

            var where = Where.Of(invocation);
            var sortKey = $"{invocation.SyntaxTree.FilePath}:{invocation.SpanStart:D8}";
            Site Failed(string reason, SyntaxNode at) =>
                new(sortKey, null, "", "", default, default, reason, Where.Of(at));

            var location = model.GetInterceptableLocation(invocation, ct);
            if (location is null) return Failed("the call can't be intercepted.", invocation);

            // The interceptor takes the method's parameters in their unreduced form: an extension method's receiver first.
            var target = method.ReducedFrom is { } reduced
                ? (reduced.IsGenericMethod ? reduced.Construct([.. method.TypeArguments]) : reduced)
                : method;
            var isExtension = method.ReducedFrom is not null || (method.IsExtensionMethod && invocation.Expression is not MemberAccessExpressionSyntax);
            var fq = SymbolDisplayFormat.FullyQualifiedFormat;
            var parameters = target.Parameters.Select((p, i) => $"{(i == 0 && method.ReducedFrom is not null ? "this " : "")}{p.Type.ToDisplayString(fq)} p{i}");
            var signature = $"public static {target.ReturnType.ToDisplayString(fq)} {{0}}({string.Join(", ", parameters)})";
            var callPrefix = $"{target.ContainingType.ToDisplayString(fq)}.{target.Name}";

            // Which unreduced parameter each lambda fills.
            var offset = method.ReducedFrom is not null ? 1 : 0;
            var arguments = new List<SiteArgument>();
            var evaluators = new List<Evaluator>();
            var translator = new ClientTranslator(model, ct);
            for (var i = 0; i < target.Parameters.Length; i++) arguments.Add(new SiteArgument($"p{i}", null, null));
            foreach (var arg in lambdaArgs)
            {
                var parameter = ClientTranslator.ParameterFor(method, arg)!;
                var index = method.Parameters.IndexOf(parameter) + offset;
                var lambda = (LambdaExpressionSyntax)arg.Expression;
                var result = translator.Translate(lambda);
                if (result.Error is { } error) return Failed(error, lambda);
                if (result.Holes.Count == 0)
                {
                    arguments[index] = new SiteArgument($"p{index}", ClientTranslator.CSharpString(result.Parts[0]), null);
                    continue;
                }
                var evaluator = Evaluator.Create(model, lambda, result, ct, out var evaluatorError);
                if (evaluatorError is not null) return Failed(evaluatorError, lambda);
                evaluators.Add(evaluator!);
                arguments[index] = new SiteArgument($"p{index}", null, evaluators.Count - 1);
            }

            _ = isExtension;
            return new Site(sortKey, location.GetInterceptsLocationAttributeSyntax(), signature, callPrefix,
                new(arguments.ToImmutableArray()), new(evaluators.ToImmutableArray()), null, where);
        }
    }

    /// <summary>An argument of the forwarded call: the parameter as is, a translated constant, or an evaluator's result.</summary>
    private sealed record SiteArgument(string Parameter, string? Constant, int? Evaluator);

    /// <summary>
    /// The method that reads a lambda's server values and joins them with the translated code. It lives in a partial
    /// part of the type that contains the lambda, so it can read the type's private members.
    /// </summary>
    private sealed record Evaluator(
        string TypeKey, string Namespace, EquatableArray<string> TypeDeclarations, EquatableArray<string> Usings,
        string ThisType, bool NeedsThis, EquatableArray<string> Locals, EquatableArray<string> Parts, EquatableArray<string> Values)
    {
        public static Evaluator? Create(SemanticModel model, LambdaExpressionSyntax lambda, ClientCodeResult result, CancellationToken ct, out string? error)
        {
            error = null;
            var containing = model.GetEnclosingSymbol(lambda.SpanStart, ct)?.ContainingType;
            if (containing is null || containing.IsImplicitlyDeclared)
            {
                error = "it uses server values, so it must be inside a partial type. Top-level statements aren't supported.";
                return null;
            }
            var chain = new List<INamedTypeSymbol>();
            for (var t = containing; t is not null; t = t.ContainingType) chain.Insert(0, t);
            foreach (var t in chain)
            {
                if (t.IsGenericType) { error = $"it uses server values, and '{t.Name}' is generic, which isn't supported."; return null; }
                if (!t.DeclaringSyntaxReferences.Any(r => r.GetSyntax(ct) is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword)))
                {
                    error = $"it uses server values, so '{t.Name}' must be partial. The generator adds a method to it that reads the values.";
                    return null;
                }
            }

            var rewriter = new CaptureRewriter(model, lambda, containing, ct);
            var values = new List<string>();
            foreach (var hole in result.Holes)
            {
                var text = rewriter.Visit(hole.Expression)!.ToString();
                values.Add(ClientTranslator.HoleCode(hole, text, hole.Route is { } route ? rewriter.Visit(route)!.ToString() : null));
            }
            if (rewriter.Error is { } e) { error = e; return null; }
            if (rewriter.NeedsThis && containing.IsValueType) { error = "it reads members of a struct, which a lambda can't capture."; return null; }

            var fq = SymbolDisplayFormat.FullyQualifiedFormat;
            var locals = rewriter.Captured
                .Select(c => $"var {c.Name} = global::Hyper.ClientCode.Local<{c.Type.ToDisplayString(fq)}>(__d, typeof({containing.ToDisplayString(fq)}), \"{c.Name}\");")
                .ToImmutableArray();
            var declarations = chain.Select(Declaration).ToImmutableArray();
            var root = lambda.SyntaxTree.GetCompilationUnitRoot(ct);
            var usings = root.Usings.Select(u => u.ToString())
                .Concat(lambda.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().SelectMany(n => n.Usings).Select(u => u.ToString()))
                .Distinct().ToImmutableArray();
            var ns = containing.ContainingNamespace.IsGlobalNamespace ? "" : containing.ContainingNamespace.ToDisplayString();
            return new Evaluator(
                containing.ToDisplayString(fq) + "|" + lambda.SyntaxTree.FilePath, ns, new(declarations), new(usings),
                containing.ToDisplayString(fq), rewriter.NeedsThis, new(locals),
                new(result.Parts.ToImmutableArray()), new(values.ToImmutableArray()));
        }

        private static string Declaration(INamedTypeSymbol t)
        {
            var kind = t.IsRecord ? (t.IsValueType ? "record struct" : "record") : t.TypeKind switch
            {
                TypeKind.Struct => "struct",
                TypeKind.Interface => "interface",
                _ => "class",
            };
            return $"{(t.IsStatic ? "static " : "")}partial {kind} {t.Name}";
        }
    }

    /// <summary>
    /// Rewrites a server value so that it compiles inside the evaluator. Captured locals and parameters keep their
    /// names, because the evaluator declares them. Members of the containing instance go through <c>__this</c>.
    /// </summary>
    private sealed class CaptureRewriter(SemanticModel model, LambdaExpressionSyntax lambda, INamedTypeSymbol containing, CancellationToken ct)
        : CSharpSyntaxRewriter
    {
        private readonly Dictionary<string, ITypeSymbol> captured = [];
        public IEnumerable<(string Name, ITypeSymbol Type)> Captured => captured.Select(c => (c.Key, c.Value));
        public bool NeedsThis { get; private set; }
        public string? Error { get; private set; }

        public override SyntaxNode? VisitThisExpression(ThisExpressionSyntax node)
        {
            NeedsThis = true;
            return SyntaxFactory.IdentifierName("__this").WithTriviaFrom(node);
        }

        public override SyntaxNode? VisitBaseExpression(BaseExpressionSyntax node)
        {
            Error ??= "it uses 'base', which a server value can't read.";
            return node;
        }

        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (node.Parent is MemberAccessExpressionSyntax ma && ma.Name == node) return node;
            if (node.Parent is MemberBindingExpressionSyntax or NameColonSyntax or NameEqualsSyntax) return node;
            if (node.Parent is AssignmentExpressionSyntax a && a.Left == node && a.Parent is InitializerExpressionSyntax) return node;

            var symbol = model.GetSymbolInfo(node, ct).Symbol;
            switch (symbol)
            {
                case ILocalSymbol { IsConst: true } constant:
                    return SyntaxFactory.ParseExpression(ClientTranslator.CSharpLiteral(constant.ConstantValue)).WithTriviaFrom(node);
                case ILocalSymbol or IParameterSymbol:
                    if (DeclaredInside(symbol)) return node;
                    var type = symbol is ILocalSymbol l ? l.Type : ((IParameterSymbol)symbol).Type;
                    if (type.IsAnonymousType) Error ??= $"it captures '{node.Identifier.Text}', whose type is anonymous.";
                    captured[node.Identifier.Text] = type;
                    return node;
                case IRangeVariableSymbol when !DeclaredInside(symbol):
                    Error ??= $"it captures the query variable '{node.Identifier.Text}', which a server value can't read.";
                    return node;
                case IFieldSymbol or IPropertySymbol or IMethodSymbol or IEventSymbol when !symbol.IsStatic && IsMemberOfContaining(symbol):
                    NeedsThis = true;
                    return SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression,
                        SyntaxFactory.IdentifierName("__this"), node.WithoutTrivia()).WithTriviaFrom(node);
                default:
                    return node;
            }
        }

        private bool DeclaredInside(ISymbol symbol) =>
            symbol.DeclaringSyntaxReferences.FirstOrDefault() is { } r && r.SyntaxTree == lambda.SyntaxTree && lambda.Span.Contains(r.Span);

        private bool IsMemberOfContaining(ISymbol symbol)
        {
            for (var t = containing; t is not null; t = t.BaseType)
                if (SymbolEqualityComparer.Default.Equals(t, symbol.ContainingType)) return true;
            return false;
        }
    }

    private static void EmitSites(SourceProductionContext spc, ImmutableArray<Site> all)
    {
        var interceptors = new StringBuilder();
        var evaluatorFiles = new Dictionary<string, (Evaluator First, StringBuilder Body)>();
        var index = 0;
        foreach (var site in all.OrderBy(s => s.SortKey, StringComparer.Ordinal))
        {
            if (site.Error is { } error)
            {
                spc.ReportDiagnostic(Diagnostic.Create(NotTranslated, site.Location.Location, error));
                continue;
            }

            var n = index++;
            var evaluatorNames = new List<string>();
            foreach (var evaluator in site.Evaluators)
            {
                var name = $"__hyperClient{n}_{evaluatorNames.Count}";
                evaluatorNames.Add($"{evaluator.ThisType}.{name}");
                if (!evaluatorFiles.TryGetValue(evaluator.TypeKey, out var file))
                    evaluatorFiles[evaluator.TypeKey] = file = (evaluator, new StringBuilder());
                WriteEvaluator(file.Body, evaluator, name);
            }

            var args = site.Arguments.Select(a =>
                a.Constant is { } c ? $"new global::Hyper.Expr({c})"
                : a.Evaluator is { } e ? $"{evaluatorNames[e]}({a.Parameter})"
                : a.Parameter);
            interceptors.Append("        ").AppendLine(site.Attribute!.Trim());
            interceptors.Append("        ").AppendLine(string.Format(site.Signature, $"Intercept{n}"));
            interceptors.Append("            => ");
            if (site.CallPrefix == "global::Hyper.Widgets.Js")
                interceptors.Append(args.Single()).AppendLine(";");
            else
                interceptors.Append(site.CallPrefix).Append('(').Append(string.Join(", ", args)).AppendLine(");");
            interceptors.AppendLine();
        }

        if (index > 0)
        {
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
            sb.AppendLine("    file static class ClientInterceptors");
            sb.AppendLine("    {");
            sb.Append(interceptors);
            sb.AppendLine("    }");
            sb.AppendLine("}");
            spc.AddSource("Hyper.ClientInterceptors.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
        }

        var fileIndex = 0;
        foreach (var (_, (first, body)) in evaluatorFiles.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable disable");
            sb.AppendLine("#pragma warning disable");
            foreach (var u in first.Usings) sb.AppendLine(u);
            sb.AppendLine();
            if (first.Namespace.Length > 0) sb.Append("namespace ").Append(first.Namespace).AppendLine(";").AppendLine();
            var depth = 0;
            foreach (var declaration in first.TypeDeclarations)
            {
                sb.Append(' ', depth * 4).AppendLine(declaration);
                sb.Append(' ', depth * 4).AppendLine("{");
                depth++;
            }
            foreach (var line in body.ToString().Split('\n'))
                if (line.Length > 0) sb.Append(' ', depth * 4).AppendLine(line.TrimEnd('\r'));
            while (depth-- > 0) sb.Append(' ', depth * 4).AppendLine("}");
            var typeName = first.ThisType.Split('.').Last().Replace("global::", "");
            spc.AddSource($"{typeName}.Client{fileIndex++}.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
        }
    }

    private static void WriteEvaluator(StringBuilder sb, Evaluator e, string name)
    {
        sb.Append("private static readonly string[] ").Append(name).Append("Parts = [")
          .Append(string.Join(", ", e.Parts.Select(ClientTranslator.CSharpString))).AppendLine("];");
        sb.AppendLine();
        sb.Append("internal static global::Hyper.Expr ").Append(name).AppendLine("(global::System.Delegate __d)");
        sb.AppendLine("{");
        if (e.NeedsThis) sb.Append("    var __this = global::Hyper.ClientCode.This<").Append(e.ThisType).AppendLine(">(__d);");
        foreach (var local in e.Locals) sb.Append("    ").AppendLine(local);
        sb.Append("    return global::Hyper.ClientCode.Join(").Append(name).Append("Parts, [")
          .Append(string.Join(", ", e.Values)).AppendLine("]);");
        sb.AppendLine("}");
        sb.AppendLine();
    }

    // Plugins

    private sealed record Plugin(string? Source, string TypeKey, string? Error, Where Location)
    {
        public static Plugin Analyze(GeneratorAttributeSyntaxContext ctx, bool isAction, CancellationToken ct)
        {
            var decl = (MethodDeclarationSyntax)ctx.TargetNode;
            var method = (IMethodSymbol)ctx.TargetSymbol;
            var where = Where.Of(decl.Identifier.Parent!);
            var type = method.ContainingType;
            var key = type.ToDisplayString() + "." + method.Name + decl.SpanStart;
            Plugin Fail(string reason) => new(null, key, reason, where);

            var name = ctx.Attributes[0].ConstructorArguments.FirstOrDefault().Value as string ?? "";
            if (!decl.Modifiers.Any(SyntaxKind.PartialKeyword) || decl.Body is not null || decl.ExpressionBody is not null)
                return Fail($"'{method.Name}' must be a partial method without a body. The generator writes the body.");
            if (!method.IsStatic) return Fail($"'{method.Name}' must be static.");

            var fq = SymbolDisplayFormat.FullyQualifiedFormat;
            string body;
            if (isAction)
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_$][A-Za-z0-9_$]*$"))
                    return Fail($"'{name}' isn't a valid name for a Datastar action.");
                body = "throw global::Hyper.ClientCode.NotTranslated();";
            }
            else
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z][a-z0-9-]*$"))
                    return Fail($"'{name}' isn't a valid name for a Datastar attribute. Use lowercase letters, digits and hyphens.");
                if (!method.IsExtensionMethod || method.Parameters[0].Type.ToDisplayString() != "Hyper.Widget"
                    || method.ReturnType.ToDisplayString() != "Hyper.Widget")
                    return Fail($"'{method.Name}' must be an extension method on Widget that returns Widget.");
                var args = method.Parameters.Skip(1).Select(p => $"(\"{ClientTranslator.Camel(p.Name)}\", (object){p.Name})");
                body = $"return global::Hyper.ClientPlugins.Attribute({method.Parameters[0].Name}, \"{name}\"{string.Concat(args.Select(a => ", " + a))});";
            }

            var modifiers = string.Join(" ", decl.Modifiers.Select(m => m.Text));
            var parameters = method.Parameters.Select((p, i) =>
                $"{(i == 0 && method.IsExtensionMethod ? "this " : "")}{p.Type.ToDisplayString(fq)} {p.Name}");
            var sb = new StringBuilder();
            sb.Append(modifiers).Append(' ').Append(method.ReturnType.ToDisplayString(fq)).Append(' ').Append(method.Name)
              .Append('(').Append(string.Join(", ", parameters)).AppendLine(")");
            sb.AppendLine("{");
            sb.Append("    ").AppendLine(body);
            sb.AppendLine("}");

            var chain = new List<INamedTypeSymbol>();
            for (var t = type; t is not null; t = t.ContainingType) chain.Insert(0, t);
            var file = new StringBuilder();
            file.AppendLine("// <auto-generated/>");
            file.AppendLine("#nullable disable");
            if (!type.ContainingNamespace.IsGlobalNamespace)
                file.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(";").AppendLine();
            var depth = 0;
            foreach (var t in chain)
            {
                file.Append(' ', depth * 4).Append(t.IsStatic ? "static " : "").Append("partial ").Append(t.IsRecord ? "record" : t.IsValueType ? "struct" : "class")
                    .Append(' ').AppendLine(t.Name);
                file.Append(' ', depth * 4).AppendLine("{");
                depth++;
            }
            foreach (var line in sb.ToString().Split('\n'))
                if (line.Length > 0) file.Append(' ', depth * 4).AppendLine(line.TrimEnd('\r'));
            while (depth-- > 0) file.Append(' ', depth * 4).AppendLine("}");
            return new(file.ToString(), key, null, where);
        }
    }

    private static void EmitPlugins(SourceProductionContext spc, ImmutableArray<Plugin> plugins)
    {
        var i = 0;
        foreach (var plugin in plugins.OrderBy(p => p.TypeKey, StringComparer.Ordinal))
        {
            if (plugin.Error is { } error) spc.ReportDiagnostic(Diagnostic.Create(BadPlugin, plugin.Location.Location, error));
            else spc.AddSource($"Hyper.Plugin{i++}.g.cs", SourceText.From(plugin.Source!, Encoding.UTF8));
        }
    }
}

/// <summary>An immutable array with value equality, so that records holding it work in the incremental pipeline.</summary>
internal readonly struct EquatableArray<T>(ImmutableArray<T> items) : IEquatable<EquatableArray<T>>, IEnumerable<T>
{
    private readonly ImmutableArray<T> items = items;
    private ImmutableArray<T> Items => items.IsDefault ? [] : items;
    public int Count => Items.Length;
    public T this[int index] => Items[index];
    public bool Equals(EquatableArray<T> other) => Items.SequenceEqual(other.Items);
    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);
    public override int GetHashCode() => Items.Aggregate(17, (h, x) => h * 31 + (x?.GetHashCode() ?? 0));
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
