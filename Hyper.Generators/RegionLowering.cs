using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

/// <summary>Validates <c>[Region]</c> declarations and lowers them into <c>Region</c> plumbing and typed <c>[Route]</c> records.</summary>
internal static class RegionLowering
{
    internal static readonly DiagnosticDescriptor InvalidRegion = new(
        "HWP100", "Invalid region declaration", "{0}", "Hyper", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private const string RegionAttributeName = "Hyper.RegionAttribute";
    private const string LoadAttributeName = "Hyper.LoadAttribute";
    private const string CommandAttributeName = "Hyper.CommandAttribute";
    private const string Framework = "global::Hyper.";
    private const string TaskName = "global::System.Threading.Tasks.Task";
    private const string FromServicesAttr = "[global::Microsoft.AspNetCore.Mvc.FromServicesAttribute] ";

    private static readonly SymbolDisplayFormat TypeFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly SymbolDisplayFormat PlainFormat = SymbolDisplayFormat.FullyQualifiedFormat;

    private enum LoadReturnKind { Sync, Task, ValueTask }

    private const string SignalTypeName = "Hyper.Signal<T>";

    /// <summary>The static <c>Signal&lt;T&gt;</c> members of a region, by name. A command parameter with the same name (ignoring case) receives that signal's value.</summary>
    private static Dictionary<string, (ISymbol Member, ITypeSymbol Value)> SignalMembers(INamedTypeSymbol type)
    {
        var found = new Dictionary<string, (ISymbol, ITypeSymbol)>(StringComparer.OrdinalIgnoreCase);
        foreach (var member in type.GetMembers())
        {
            var memberType = member switch
            {
                IFieldSymbol { IsStatic: true, IsImplicitlyDeclared: false } f => f.Type,
                IPropertySymbol { IsStatic: true, GetMethod: not null } p => p.Type,
                _ => null,
            };
            if (memberType is INamedTypeSymbol { IsGenericType: true } named &&
                named.OriginalDefinition.ToDisplayString() == SignalTypeName)
                found.TryAdd(member.Name, (member, named.TypeArguments[0]));
        }
        return found;
    }

    private static bool SameSignalType(ITypeSymbol parameter, ITypeSymbol value)
    {
        if (SymbolEqualityComparer.Default.Equals(parameter, value)) return true;
        return parameter is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable &&
            SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], value);
    }

    /// <summary>The C# that reads one signal for a parameter. A missing signal gives "" for a string, an empty array for an array and the default for any other type.</summary>
    private static string ReadSignal(string signalsVar, string regionName, ISymbol member, IParameterSymbol parameter)
    {
        var read = $"{signalsVar}.Get({regionName}.{Identifier(member.Name)})";
        if (IsNullable(parameter.Type)) return read;
        if (parameter.Type.SpecialType == SpecialType.System_String) return $"({read} ?? \"\")";
        if (parameter.Type is IArrayTypeSymbol) return $"({read} ?? [])";
        return parameter.Type.IsValueType ? read : read + "!";
    }

    private sealed record CommandOp(IMethodSymbol Method, AttributeData Attribute, string Verb, string SuffixPath, string FullPath, IParameterSymbol[] RouteParameters);

    internal sealed record LocationInfo(string Path, TextSpan Span, LinePositionSpan LineSpan)
    {
        public static LocationInfo? From(Location? location) =>
            location?.SourceTree is { } tree
                ? new LocationInfo(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span)
                : null;

        public Location ToLocation() => Location.Create(Path, Span, LineSpan);
    }

    internal sealed record DiagnosticInfo(string Id, LocationInfo? Location, string Arg0, string? Arg1 = null)
    {
        public Diagnostic ToDiagnostic() => Id == "HWR108"
            ? Diagnostic.Create(RouteGenerator.DuplicateRoute, Location?.ToLocation(), Arg0, Arg1 ?? "")
            : Diagnostic.Create(InvalidRegion, Location?.ToLocation(), Arg0);
    }

    internal sealed record RouteEntry(string Key, string DisplayName, LocationInfo? Location, bool IsRegion);

    internal sealed record RegionModel(
        string HintName,
        string? Source,
        EquatableArray<RouteEntry> Routes,
        EquatableArray<DiagnosticInfo> Diagnostics);

    private sealed class InvalidDeclaration(ISymbol? symbol, string message) : ArgumentException(message)
    {
        public Location? Location => symbol?.Locations.FirstOrDefault();
    }

    internal static string Generate(CSharpCompilation compilation, Action<Diagnostic> report)
    {
        var output = new StringBuilder();
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var tree in compilation.SyntaxTrees)
        {
            var semantic = compilation.GetSemanticModel(tree);
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.AttributeLists.Count == 0 ||
                    semantic.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type ||
                    Attribute(type, RegionAttributeName) is not { } regionAttr || !seen.Add(type))
                    continue;

                var model = AnalyzeType(type, declaration, regionAttr, emitRouteStubs: false);
                foreach (var diagnostic in model.Diagnostics)
                    report(diagnostic.ToDiagnostic());
                if (model.Source is not null)
                    output.AppendLine(model.Source);
            }
        }
        return output.ToString();
    }

    internal static RegionModel Analyze(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
    {
        var type = (INamedTypeSymbol)ctx.TargetSymbol;
        var declaration = (TypeDeclarationSyntax)ctx.TargetNode;
        return AnalyzeType(type, declaration, ctx.Attributes[0], emitRouteStubs: true);
    }

    private static RegionModel AnalyzeType(INamedTypeSymbol type, TypeDeclarationSyntax declaration, AttributeData regionAttr, bool emitRouteStubs)
    {
        var fullName = type.ToDisplayString(PlainFormat);
        var hintBase = fullName.StartsWith("global::", StringComparison.Ordinal) ? fullName["global::".Length..] : fullName;
        var hintName = hintBase + ".Region.g.cs";
        var fallbackLocation = LocationInfo.From(declaration.Identifier.GetLocation());
        var diagnostics = new List<DiagnosticInfo>();
        var routes = new List<RouteEntry>();

        try
        {
            if (declaration is not RecordDeclarationSyntax record ||
                !TemplateGenerator.Types.DerivesFrom(type, "Hyper.Region") ||
                type.ContainingType is not null ||
                type.IsGenericType ||
                type.IsAbstract ||
                !record.Modifiers.Any(SyntaxKind.PartialKeyword))
                throw new InvalidDeclaration(type, $"{type.Name} must be a concrete, non-generic, top-level partial Region record.");

            if (!IsAtLeastInternal(type.DeclaredAccessibility) || type.IsFileLocal)
                throw new InvalidDeclaration(type, $"{type.Name} must be at least internal, because generated endpoints refer to it.");

            var source = Emit(type, regionAttr, emitRouteStubs, routes);
            return new RegionModel(hintName, source, new([.. routes]), new([.. diagnostics]));
        }
        catch (InvalidDeclaration e)
        {
            diagnostics.Add(new("HWP100", LocationInfo.From(e.Location) ?? fallbackLocation, e.Message));
        }
        catch (ArgumentException e)
        {
            diagnostics.Add(new("HWP100", fallbackLocation, e.Message));
        }

        return new RegionModel(hintName, null, new([.. routes]), new([.. diagnostics]));
    }

    private static AttributeData? Attribute(ISymbol symbol, string name) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);

    private static string Argument(AttributeData attr, int index) =>
        attr.ConstructorArguments.ElementAtOrDefault(index).Value as string ?? "";

    private static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);

    private static string Identifier(string text) => "@" + text;

    private static string Type(ITypeSymbol type) => type.ToDisplayString(TypeFormat);

    private static bool IsAtLeastInternal(Accessibility accessibility) =>
        accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    private static bool IsToken(IParameterSymbol parameter) =>
        parameter.Type.ToDisplayString() == "System.Threading.CancellationToken";

    private static bool IsServiceAttribute(AttributeData attr) => attr.AttributeClass?.ToDisplayString() is
        "Microsoft.AspNetCore.Mvc.FromServicesAttribute" or "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute";

    private static bool IsRequestParameter(IParameterSymbol parameter) => parameter.Type.ToDisplayString() is
        "Microsoft.AspNetCore.Http.HttpContext" or "Microsoft.AspNetCore.Http.HttpRequest"
        or "System.Security.Claims.ClaimsPrincipal";

    private static bool IsAuthorize(AttributeData attr) =>
        attr.AttributeClass is { } type &&
        (type.ToDisplayString() == "Microsoft.AspNetCore.Authorization.AuthorizeAttribute" ||
         type.AllInterfaces.Any(i => i.ToDisplayString() == "Microsoft.AspNetCore.Authorization.IAuthorizeData"));

    private static bool IsAllowAnonymous(AttributeData attr) =>
        attr.AttributeClass is { } type &&
        (type.ToDisplayString() == "Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute" ||
         type.AllInterfaces.Any(i => i.ToDisplayString() == "Microsoft.AspNetCore.Authorization.IAllowAnonymous"));

    private static AttributeData? Usage(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
            if (Attribute(current, "System.AttributeUsageAttribute") is { } usage) return usage;
        return null;
    }

    private static IEnumerable<AttributeData> EndpointAttributes(
        IEnumerable<AttributeData> regionAttrs, IEnumerable<AttributeData> methodAttrs)
    {
        var methodList = methodAttrs.ToArray();
        foreach (var attribute in regionAttrs)
        {
            if (attribute.AttributeClass is not { } type) continue;
            if (type.ToDisplayString() == RegionAttributeName) continue;
            var usage = Usage(type);
            if (usage?.ConstructorArguments.FirstOrDefault().Value is int targets &&
                (targets & (int)AttributeTargets.Method) == 0)
                continue;
            var repeatable = usage?.NamedArguments.Any(x => x.Key == "AllowMultiple" && x.Value.Value is true) == true;
            if (repeatable || !methodList.Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, type)))
                yield return attribute;
        }
        foreach (var attribute in methodList) yield return attribute;
    }

    private static string Attributes(IEnumerable<AttributeData> attributes) =>
        string.Concat(attributes.Select(a => RouteGenerator.FormatAttribute(a) + " "));

    private static string Unique(string name, HashSet<string> used)
    {
        while (!used.Add(name)) name = "_" + name;
        return name;
    }

    private static bool IsNullable(ITypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
        type.NullableAnnotation == NullableAnnotation.Annotated;

    private static string Emit(INamedTypeSymbol type, AttributeData regionAttr, bool emitRouteStubs, List<RouteEntry> routes)
    {
        var template = Argument(regionAttr, 0);
        var group = regionAttr.NamedArguments.FirstOrDefault(p => p.Key == "Group").Value.Value as string;
        if (group is not null && string.IsNullOrWhiteSpace(group))
            throw new InvalidDeclaration(type, $"The group of region {type.Name} must not be empty or white space.");

        var loadRouteKey = RouteGenerator.RouteKeyOfPattern("GET " + template)
            ?? throw new InvalidDeclaration(type, $"Region {type.Name} template '{template}' must start with '/', contain no query string, and use plain placeholders.");

        var primary = type.InstanceConstructors.FirstOrDefault(c =>
            c.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is RecordDeclarationSyntax { ParameterList: not null }));
        var regionParameters = primary?.Parameters.ToArray() ?? [];
        foreach (var p in regionParameters)
            if (p.Name == "Handle")
                throw new InvalidDeclaration(p, $"{type.Name} cannot use Handle as a region parameter.");

        var placeholders = Regex.Matches(template, @"\{([^{}]+)\}").Select(m => m.Groups[1].Value).ToArray();
        var pathParameters = new List<IParameterSymbol>(placeholders.Length);
        var matched = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        foreach (var placeholder in placeholders)
        {
            var match = regionParameters.FirstOrDefault(p => string.Equals(p.Name, placeholder, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDeclaration(type, $"Region {type.Name} template placeholder '{{{placeholder}}}' has no matching positional parameter.");
            if (match.HasExplicitDefaultValue || !RouteGenerator.IsRequiredRouteType(match.Type))
                throw new InvalidDeclaration(match, $"Path parameter '{match.Name}' on region {type.Name} must be a non-nullable, required route type.");
            if (!matched.Add(match))
                throw new InvalidDeclaration(match, $"Duplicate path parameter '{match.Name}' on region {type.Name}.");
            pathParameters.Add(match);
        }

        var queryParameters = new List<IParameterSymbol>();
        foreach (var p in regionParameters)
        {
            if (matched.Contains(p)) continue;
            if (!RouteGenerator.IsSupportedQueryType(p.Type, p.HasExplicitDefaultValue))
                throw new InvalidDeclaration(p, $"Query parameter '{p.Name}' on region {type.Name} must be a supported route type and either nullable or have a default value.");
            queryParameters.Add(p);
        }

        var methods = type.GetMembers().OfType<IMethodSymbol>().ToArray();
        var loadMethods = methods.Where(m => Attribute(m, LoadAttributeName) is not null).ToArray();
        if (loadMethods.Length == 0)
            throw new InvalidDeclaration(type, $"{type.Name} must declare one [Load] method.");
        if (loadMethods.Length > 1)
            throw new InvalidDeclaration(loadMethods[1], $"{type.Name} can declare only one [Load] method.");

        var load = loadMethods[0];
        if (load.IsStatic || load.IsGenericMethod)
            throw new InvalidDeclaration(load, $"[Load] method {load.Name} must be a non-generic instance method.");

        var loadReturn = ClassifyLoadReturn(load.ReturnType)
            ?? throw new InvalidDeclaration(load, $"[Load] method {load.Name} must return Widget, Task<Widget>, or ValueTask<Widget>.");

        foreach (var p in load.Parameters)
        {
            if (p.RefKind != RefKind.None || p.IsParams)
                throw new InvalidDeclaration(p, $"Parameter '{p.Name}' on [Load] method {load.Name} cannot use ref, out, in, or params.");
            if (p.Type.ToDisplayString() == "Microsoft.AspNetCore.Http.HttpResponse")
                throw new InvalidDeclaration(p, $"[Load] method {load.Name} cannot take HttpResponse because streaming responses flush headers before loading.");
            if (p.Type.ToDisplayString() == "Hyper.Signals")
                throw new InvalidDeclaration(p, $"[Load] method {load.Name} cannot take Signals. Put query parameters on the [Region] record or read signals in a [Command].");
            var badAttr = p.GetAttributes().FirstOrDefault(a => !IsServiceAttribute(a));
            if (badAttr is not null)
                throw new InvalidDeclaration(p, $"Parameter '{p.Name}' on [Load] method {load.Name} cannot use [{badAttr.AttributeClass?.Name}]. Put route and query parameters on the [Region] record.");
            if (p.HasExplicitDefaultValue && !IsToken(p) && !IsNullable(p.Type))
                throw new InvalidDeclaration(p, $"Parameter '{p.Name}' on [Load] method {load.Name} cannot have a default value. Put query parameters on the [Region] record.");
            if (!IsToken(p) && !IsRequestParameter(p) && p.Type.ToDisplayString() != "System.IServiceProvider" &&
                !p.GetAttributes().Any(IsServiceAttribute) && RouteGenerator.IsSupportedQueryType(p.Type, hasDefault: true))
                throw new InvalidDeclaration(p, $"Parameter '{p.Name}' on [Load] method {load.Name} looks like a route or query parameter. Move it to the [Region] record or add [FromServices] if it is a service.");
        }

        var commands = ParseCommands(methods, template, regionParameters);

        var forbiddenMembers = new HashSet<string>(StringComparer.Ordinal)
        {
            "Actions", "RegionActions", "DefaultKey", "RefreshUrl", "LoadInRequestAsync",
            "AuthorizeInRequestAsync", "__LoadRoute", "__LoadRouteFor", "__authorize",
        };
        foreach (var cmd in commands)
            forbiddenMembers.Add($"__{cmd.Method.Name}Route");
        foreach (var member in forbiddenMembers)
            if (type.GetMembers(member).Any())
                throw new InvalidDeclaration(type.GetMembers(member).First(), $"{type.Name}.{member} conflicts with a generated region member.");

        var actionNames = new HashSet<string>(StringComparer.Ordinal) { "Refresh", "__region" };
        foreach (var cmd in commands)
            if (!actionNames.Add(cmd.Method.Name))
                throw new InvalidDeclaration(cmd.Method, $"[Command] method {cmd.Method.Name} conflicts with a generated action name on Actions.");

        routes.Add(new RouteEntry(loadRouteKey, $"{type.Name}.__LoadRoute", LocationInfo.From(load.Locations.FirstOrDefault()), IsRegion: true));
        foreach (var cmd in commands)
        {
            var cmdKey = RouteGenerator.RouteKeyOfPattern(cmd.Verb + " " + cmd.FullPath)!;
            routes.Add(new RouteEntry(cmdKey, $"{type.Name}.__{cmd.Method.Name}Route", LocationInfo.From(cmd.Method.Locations.FirstOrDefault()), IsRegion: true));
        }

        var sb = new StringBuilder();
        var hasNamespace = !type.ContainingNamespace.IsGlobalNamespace;
        if (hasNamespace) sb.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        var regionName = Identifier(type.Name);
        sb.Append("partial record ").Append(regionName).AppendLine(" {");

        // DefaultKey from path segments only (never query params)
        sb.Append("protected override string DefaultKey => ").Append(DefaultKeyExpression(template, pathParameters)).AppendLine(";");
        sb.AppendLine("protected override string RefreshUrl => __LoadRouteFor().Url;");

        var orderedLoadRouteParams = OrderRouteParameters(pathParameters, [], queryParameters);
        var thisLoadArgs = string.Join(", ", orderedLoadRouteParams.Select(p => "this." + Identifier(p.Name)));
        sb.AppendLine($"private __LoadRoute __LoadRouteFor() => new({thisLoadArgs});");

        // Use the same parameter selection for the browser payload and the server binder.
        var declaredSignals = SignalMembers(type);
        IParameterSymbol[] BoundSignals(CommandOp command) => command.Method.Parameters
            .Where(p => !command.RouteParameters.Contains(p, SymbolEqualityComparer.Default)
                && declaredSignals.ContainsKey(p.Name) && p.GetAttributes().Length == 0)
            .ToArray();

        // Actions struct
        sb.AppendLine($"private readonly record struct RegionActions({regionName} __region) {{");
        sb.AppendLine("public global::Hyper.Expr Refresh(bool history = false) => __region.RefreshExpr(__region.__LoadRouteFor(), history);");
        sb.AppendLine($"public global::Hyper.Expr Refresh({regionName} target, bool history = false) {{");
        sb.AppendLine("global::System.ArgumentNullException.ThrowIfNull(target);");
        sb.AppendLine("if (target.Key != __region.Key)");
        sb.AppendLine("throw new global::System.ArgumentException($\"Refresh target key '{target.Key}' does not match region key '{__region.Key}'.\", nameof(target));");
        sb.AppendLine("return __region.RefreshExpr(target.__LoadRouteFor(), history);");
        sb.AppendLine("}");

        foreach (var cmd in commands)
        {
            var orderedCmdParams = OrderRouteParameters(pathParameters, cmd.RouteParameters, queryParameters);
            var paramDecls = string.Join(", ", cmd.RouteParameters.Select(p => $"{Type(p.Type)} {Identifier(p.Name)}"));
            var routeArgs = string.Join(", ", orderedCmdParams.Select(p =>
                cmd.RouteParameters.Contains(p, SymbolEqualityComparer.Default) ? Identifier(p.Name) : "this.__region." + Identifier(p.Name)));
            var sent = cmd.Method.Parameters.Any(p => p.Type.ToDisplayString() == "Hyper.Signals")
                ? declaredSignals.Values.Select(s => s.Member)
                : BoundSignals(cmd).Select(p => declaredSignals[p.Name].Member);
            var signalArgs = string.Concat(sent.Select(member => $", {regionName}.{Identifier(member.Name)}"));
            sb.AppendLine($"public global::Hyper.Expr {Identifier(cmd.Method.Name)}({paramDecls}) => this.__region.CommandExpr(new __{cmd.Method.Name}Route({routeArgs}){signalArgs});");
        }
        sb.AppendLine("}");
        sb.AppendLine("private RegionActions Actions => new(this);");

        // Attributes and SSR AuthorizeInRequestAsync
        var regionAttributes = type.GetAttributes();
        var loadMethodAttributes = load.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() != LoadAttributeName).ToArray();
        var loadEndpointAttributes = EndpointAttributes(regionAttributes, loadMethodAttributes).ToArray();

        if (!loadEndpointAttributes.Any(IsAllowAnonymous))
        {
            var authorizeAttrs = loadEndpointAttributes.Where(IsAuthorize).ToArray();
            if (authorizeAttrs.Length > 0)
            {
                var objects = string.Join(", ", authorizeAttrs.Select(RouteGenerator.FormatAttributeObject));
                sb.AppendLine($"private static readonly global::Microsoft.AspNetCore.Authorization.IAuthorizeData[] __authorize = [{objects}];");
                sb.AppendLine("protected override global::System.Threading.Tasks.Task<bool> AuthorizeInRequestAsync(global::Microsoft.AspNetCore.Http.HttpContext http) => AuthorizeAsync(http, __authorize);");
            }
        }

        // LoadInRequestAsync
        sb.AppendLine($"protected override {TaskName}<{Framework}Widget> LoadInRequestAsync(global::Microsoft.AspNetCore.Http.HttpContext http, global::System.Threading.CancellationToken ct) {{");
        var callArgs = new List<string>(load.Parameters.Length);
        for (var i = 0; i < load.Parameters.Length; i++)
        {
            var varName = $"__arg{i}";
            sb.Append("var ").Append(varName).Append(" = ").Append(ResolveLoadArgument(load.Parameters[i])).AppendLine(";");
            callArgs.Add(varName);
        }
        var loadInvoke = $"this.{Identifier(load.Name)}({string.Join(", ", callArgs)})";
        sb.AppendLine(loadReturn switch
        {
            LoadReturnKind.Sync => $"return {TaskName}.FromResult<{Framework}Widget>({loadInvoke});",
            LoadReturnKind.ValueTask => $"return {loadInvoke}.AsTask();",
            _ => $"return {loadInvoke};",
        });
        sb.AppendLine("}");

        string RouteAttr(string pattern) => $"[{Framework}RouteAttribute({Literal(pattern)}{(group is null ? "" : $", Group = {Literal(group)}")})]";
        string CtorDecl(IReadOnlyList<IParameterSymbol> parameters) =>
            string.Join(", ", parameters.Select(p => $"{Type(p.Type)} {Identifier(p.Name)}{(p.HasExplicitDefaultValue ? " = " + RouteGenerator.FormatDefault(p) : "")}"));
        string RegionArgsFrom(string routeVar) =>
            string.Join(", ", regionParameters.Select(p => routeVar + "." + Identifier(p.Name)));

        // __LoadRoute
        var loadUsedNames = load.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var loadRouteVar = Unique("__route", loadUsedNames);
        loadUsedNames.Add(loadRouteVar);
        var loadLocalVar = Unique("__region", loadUsedNames);
        loadUsedNames.Add(loadLocalVar);
        var loadHttpParam = load.Parameters.FirstOrDefault(p => p.Type.ToDisplayString() == "Microsoft.AspNetCore.Http.HttpContext");
        var loadHttpExpr = loadHttpParam is not null ? Identifier(loadHttpParam.Name) : Unique("__http", loadUsedNames);
        if (loadHttpParam is null) loadUsedNames.Add(loadHttpExpr);
        var loadCtVar = Unique("__ct", loadUsedNames);
        var loadHandlerParamList = load.Parameters
            .Where(p => p.Type.ToDisplayString() != "System.Threading.CancellationToken")
            .Select(LoadEndpointParameter)
            .ToList();
        if (loadHttpParam is null)
            loadHandlerParamList.Add($"global::Microsoft.AspNetCore.Http.HttpContext {loadHttpExpr}");
        var loadHandlerParams = string.Join(", ", loadHandlerParamList);
        var loadCallArgs = string.Join(", ", load.Parameters.Select(p =>
            p.Type.ToDisplayString() == "System.Threading.CancellationToken" ? loadCtVar : Identifier(p.Name)));
        sb.AppendLine(RouteAttr("GET " + template));
        sb.AppendLine($"internal sealed partial record __LoadRoute({CtorDecl(orderedLoadRouteParams)}){(emitRouteStubs ? $" : {Framework}IRoute" : "")} {{");
        if (emitRouteStubs)
            foreach (var line in RouteGenerator.EmitRouteUrlMembers("GET", template, orderedLoadRouteParams))
                sb.AppendLine(line);
        var loadAttrText = Attributes(loadEndpointAttributes);
        sb.AppendLine($"{loadAttrText}public static {TaskName}<{Framework}Patch> Handle(__LoadRoute {loadRouteVar}{(loadHandlerParams.Length > 0 ? ", " + loadHandlerParams : "")}) {{");
        sb.AppendLine($"var {loadLocalVar} = new {regionName}({RegionArgsFrom(loadRouteVar)});");
        var invokeExpr = $"{loadLocalVar}.{Identifier(load.Name)}({loadCallArgs})";
        var loadBody = loadReturn switch
        {
            LoadReturnKind.Sync => $"{TaskName}.FromResult<{Framework}Widget>({invokeExpr})",
            LoadReturnKind.ValueTask => $"{invokeExpr}.AsTask()",
            _ => invokeExpr,
        };
        sb.AppendLine($"return {loadLocalVar}.ReplaceLoadAsync({loadHttpExpr}, {loadCtVar} => {loadBody});");
        sb.AppendLine("}");
        sb.AppendLine("}");

        // Commands
        foreach (var cmd in commands)
        {
            var orderedCmdParams = OrderRouteParameters(pathParameters, cmd.RouteParameters, queryParameters);
            var cmdUsedNames = cmd.Method.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var cmdRouteVar = Unique("__route", cmdUsedNames);
            var signalParams = BoundSignals(cmd);
            var signalsParam = cmd.Method.Parameters.FirstOrDefault(p => p.Type.ToDisplayString() == "Hyper.Signals");
            var signalsVar = signalsParam is not null ? Identifier(signalsParam.Name) : Unique("__signals", cmdUsedNames);
            var injected = signalsParam is null && signalParams.Length > 0;
            var cmdHandlerParams = string.Join(", ", cmd.Method.Parameters
                .Where(p => !cmd.RouteParameters.Contains(p, SymbolEqualityComparer.Default) && !signalParams.Contains(p, SymbolEqualityComparer.Default))
                .Select(RouteGenerator.FormatParameter)
                .Concat(injected ? [$"{Framework}Signals {signalsVar}"] : []));
            var cmdCallArgs = string.Join(", ", cmd.Method.Parameters.Select(p =>
                cmd.RouteParameters.Contains(p, SymbolEqualityComparer.Default)
                    ? cmdRouteVar + "." + Identifier(p.Name)
                    : signalParams.Contains(p, SymbolEqualityComparer.Default)
                        ? ReadSignal(signalsVar, regionName, declaredSignals[p.Name].Member, p)
                        : Identifier(p.Name)));
            var cmdAttrs = cmd.Method.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() != CommandAttributeName).ToArray();
            var cmdEndpointAttrs = Attributes(EndpointAttributes(regionAttributes, cmdAttrs));
            var fullPattern = cmd.Verb + " " + cmd.FullPath;
            sb.AppendLine(RouteAttr(fullPattern));
            sb.AppendLine($"internal sealed partial record __{cmd.Method.Name}Route({CtorDecl(orderedCmdParams)}){(emitRouteStubs ? $" : {Framework}IRoute" : "")} {{");
            if (emitRouteStubs)
                foreach (var line in RouteGenerator.EmitRouteUrlMembers(cmd.Verb, cmd.FullPath, orderedCmdParams))
                    sb.AppendLine(line);
            sb.AppendLine($"{cmdEndpointAttrs}public static {Type(cmd.Method.ReturnType)} Handle(__{cmd.Method.Name}Route {cmdRouteVar}{(cmdHandlerParams.Length > 0 ? ", " + cmdHandlerParams : "")}) =>");
            sb.AppendLine($"new {regionName}({RegionArgsFrom(cmdRouteVar)}).{Identifier(cmd.Method.Name)}({cmdCallArgs});");
            sb.AppendLine("}");
        }

        sb.AppendLine("}");
        if (hasNamespace) sb.AppendLine("}");
        return sb.ToString();
    }

    private static LoadReturnKind? ClassifyLoadReturn(ITypeSymbol type)
    {
        var display = type.ToDisplayString();
        if (display == "Hyper.Widget") return LoadReturnKind.Sync;
        if (display == "System.Threading.Tasks.Task<Hyper.Widget>") return LoadReturnKind.Task;
        if (display == "System.Threading.Tasks.ValueTask<Hyper.Widget>") return LoadReturnKind.ValueTask;
        return null;
    }

    private static List<CommandOp> ParseCommands(IMethodSymbol[] methods, string template, IParameterSymbol[] regionParameters)
    {
        var list = new List<CommandOp>();
        foreach (var method in methods)
        {
            if (Attribute(method, CommandAttributeName) is not { } attr) continue;
            if (method.IsStatic || method.IsGenericMethod)
                throw new InvalidDeclaration(method, $"[Command] method {method.Name} must be a non-generic instance method.");

            var pattern = Argument(attr, 0);
            var parts = pattern.Split(' ', 2);
            if (parts is not [var verb, var suffixPath] || verb is not ("POST" or "PUT" or "PATCH" or "DELETE") || !suffixPath.StartsWith('/'))
                throw new InvalidDeclaration(method, $"[Command] method {method.Name} needs a write verb (POST, PUT, PATCH, or DELETE) and a path starting with '/'.");

            if (RouteGenerator.RouteKeyOfPattern(pattern) is null)
                throw new InvalidDeclaration(method, $"[Command] method {method.Name} route '{pattern}' has an invalid template.");

            var fullPath = template.TrimEnd('/') + (suffixPath == "/" && template != "/" ? "" : suffixPath);
            if (RouteGenerator.RouteKeyOfPattern(verb + " " + fullPath) is null)
                throw new InvalidDeclaration(method, $"[Command] method {method.Name} combined route '{verb} {fullPath}' has an invalid or duplicate placeholder.");

            var keys = Regex.Matches(suffixPath, @"\{([^{}]+)\}").Select(m => m.Groups[1].Value).ToArray();
            var routeParams = new List<IParameterSymbol>(keys.Length);
            foreach (var key in keys)
            {
                var p = method.Parameters.FirstOrDefault(param => string.Equals(param.Name, key, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDeclaration(method, $"[Command] method {method.Name} placeholder '{{{key}}}' has no matching parameter.");
                if (p.HasExplicitDefaultValue || p.Name == "Handle" || !RouteGenerator.IsRequiredRouteType(p.Type) ||
                    p.GetAttributes().Length > 0 || regionParameters.Any(other => other.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDeclaration(p, $"[Command] parameter '{p.Name}' on {method.Name} must be a required, non-nullable route type not duplicating a region parameter.");
                routeParams.Add(p);
            }

            foreach (var p in method.Parameters)
            {
                if (p.RefKind != RefKind.None || p.IsParams)
                    throw new InvalidDeclaration(p, $"Parameter '{p.Name}' on [Command] method {method.Name} cannot use ref, out, in, or params.");
            }

            var signalMembers = SignalMembers(method.ContainingType);
            foreach (var p in method.Parameters)
                if (!routeParams.Contains(p, SymbolEqualityComparer.Default) && p.GetAttributes().Length == 0 &&
                    signalMembers.TryGetValue(p.Name, out var signal) && !SameSignalType(p.Type, signal.Value))
                    throw new InvalidDeclaration(p, $"[Command] parameter '{p.Name}' on {method.Name} shares its name with signal {signal.Member.Name}, which holds {signal.Value.ToDisplayString()}. Change the parameter's type to match, or rename it.");

            if (!RouteGenerator.IsSupportedReturn(method.ReturnType, out _))
                throw new InvalidDeclaration(method, $"[Command] method {method.Name} must return Page, Patch, IResult, a Task or ValueTask of those, or IAsyncEnumerable<Patch>.");

            list.Add(new CommandOp(method, attr, verb, suffixPath, fullPath, [.. routeParams]));
        }
        return list;
    }

    private static IReadOnlyList<IParameterSymbol> OrderRouteParameters(
        IReadOnlyList<IParameterSymbol> pathParams,
        IReadOnlyList<IParameterSymbol> cmdPathParams,
        IReadOnlyList<IParameterSymbol> queryParams) =>
        [
            .. pathParams,
            .. cmdPathParams,
            .. queryParams.Where(p => !p.HasExplicitDefaultValue),
            .. queryParams.Where(p => p.HasExplicitDefaultValue),
        ];

    private static string DefaultKeyExpression(string template, IReadOnlyList<IParameterSymbol> pathParams)
    {
        var parts = new List<string>();
        var i = 0;
        var literal = new StringBuilder();
        while (i < template.Length)
        {
            if (template[i] != '{')
            {
                literal.Append(template[i++]);
                continue;
            }
            if (literal.Length > 0)
            {
                parts.Add(Literal(literal.ToString()));
                literal.Clear();
            }
            var end = template.IndexOf('}', i);
            var name = template.Substring(i + 1, end - i - 1);
            var param = pathParams.First(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            parts.Add(RouteGenerator.FormatUrlSegment(param.Type, "this." + Identifier(param.Name))!);
            i = end + 1;
        }
        if (literal.Length > 0) parts.Add(Literal(literal.ToString()));
        return parts.Count == 1 && parts[0].StartsWith("\"", StringComparison.Ordinal)
            ? parts[0]
            : $"string.Concat({string.Join(", ", parts)})";
    }

    private static string ResolveLoadArgument(IParameterSymbol parameter)
    {
        if (IsToken(parameter)) return "ct";
        var full = parameter.Type.ToDisplayString();
        if (full == "Microsoft.AspNetCore.Http.HttpContext") return "http";
        if (full == "Microsoft.AspNetCore.Http.HttpRequest") return "http.Request";
        if (full == "System.Security.Claims.ClaimsPrincipal") return "http.User";
        if (full == "System.IServiceProvider") return "http.RequestServices";

        var nonNull = parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(PlainFormat);
        var nullable = IsNullable(parameter.Type);
        var keyed = parameter.GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute");
        if (keyed is not null)
        {
            var key = RouteGenerator.FormatConstant(keyed.ConstructorArguments[0]);
            var method = nullable ? "GetKeyedService" : "GetRequiredKeyedService";
            return $"global::Microsoft.Extensions.DependencyInjection.ServiceProviderKeyedServiceExtensions.{method}<{nonNull}>(http.RequestServices, {key})";
        }
        var svcMethod = nullable ? "GetService" : "GetRequiredService";
        return $"global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.{svcMethod}<{nonNull}>(http.RequestServices)";
    }

    private static string LoadEndpointParameter(IParameterSymbol parameter)
    {
        if (IsToken(parameter) || IsRequestParameter(parameter))
            return RouteGenerator.FormatParameter(parameter);

        var attributes = parameter.GetAttributes().Where(IsServiceAttribute).ToArray();
        var prefix = attributes.Length == 0
            ? FromServicesAttr
            : string.Concat(attributes.Select(a => RouteGenerator.FormatAttribute(a) + " "));
        var suffix = parameter.HasExplicitDefaultValue ? " = " + RouteGenerator.FormatDefault(parameter) : "";
        return $"{prefix}{Type(parameter.Type)} {Identifier(parameter.Name)}{suffix}";
    }
}
