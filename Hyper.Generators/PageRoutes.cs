using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hyper.Generators;

/// <summary>Lowers page lifecycle declarations to ordinary typed routes before ASP.NET generates its request delegates.</summary>
internal static class PageRoutes
{
    private static readonly DiagnosticDescriptor InvalidPage = new(
        "HWP100", "Invalid page lifecycle declaration", "{0}", "Hyper", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private const string Page = "Hyper.PageRouteAttribute";
    private const string Load = "Hyper.LoadAttribute";
    private const string Command = "Hyper.CommandAttribute";
    private const string Framework = "global::Hyper.";
    private const string Token = "System.Threading.CancellationToken";
    private const string Task = "global::System.Threading.Tasks.Task";
    private const string FromServices = "[global::Microsoft.AspNetCore.Mvc.FromServicesAttribute] ";

    private static readonly SymbolDisplayFormat TypeName =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private sealed record Operation(IMethodSymbol Method, AttributeData Attribute, string Region, string Member);

    private sealed class InvalidOperationDeclaration(IMethodSymbol method, string message) : ArgumentException(message)
    {
        internal Location? Location => method.Locations.FirstOrDefault();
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
                    Attribute(type, Page) is not { } route || !seen.Add(type))
                    continue;
                try
                {
                    if (declaration is not RecordDeclarationSyntax record)
                        throw new ArgumentException($"{type.Name} must be a partial Page record.");
                    Emit(output, type, record, route);
                }
                catch (ArgumentException e)
                {
                    var location = (e as InvalidOperationDeclaration)?.Location ?? declaration.Identifier.GetLocation();
                    report(Diagnostic.Create(InvalidPage, location, e.Message));
                }
            }
        }
        return output.ToString();
    }

    private static AttributeData? Attribute(ISymbol symbol, string name) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);

    private static string Argument(AttributeData attr, int index) =>
        attr.ConstructorArguments.ElementAtOrDefault(index).Value as string ?? "";

    private static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);

    private static string Identifier(string text) => "@" + text;

    private static string Member(string region) => char.ToUpperInvariant(region[0]) + region[1..];

    private static string Type(ITypeSymbol type) => type.ToDisplayString(TypeName);

    private static bool IsToken(IParameterSymbol parameter) => parameter.Type.ToDisplayString() == Token;

    private static bool IsService(AttributeData attr) => attr.AttributeClass?.ToDisplayString() is
        "Microsoft.AspNetCore.Mvc.FromServicesAttribute" or "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute";

    private static bool IsAuthorization(AttributeData attr) => attr.AttributeClass?.ToDisplayString() is
        "Microsoft.AspNetCore.Authorization.AuthorizeAttribute" or "Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute";

    private static bool IsRequestParameter(IParameterSymbol parameter) => parameter.Type.ToDisplayString() is
        "Microsoft.AspNetCore.Http.HttpContext" or "Microsoft.AspNetCore.Http.HttpRequest"
        or "Microsoft.AspNetCore.Http.HttpResponse" or "System.Security.Claims.ClaimsPrincipal";

    private static AttributeData? Usage(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
            if (Attribute(current, "System.AttributeUsageAttribute") is { } usage) return usage;
        return null;
    }

    private static IEnumerable<AttributeData> EndpointAttributes(
        IEnumerable<AttributeData> page, IEnumerable<AttributeData> method)
    {
        var methodAttributes = method.ToArray();
        foreach (var attribute in page)
        {
            if (attribute.AttributeClass is not { } type) continue;
            var usage = Usage(type);
            if (usage?.ConstructorArguments.FirstOrDefault().Value is int targets &&
                (targets & (int)AttributeTargets.Method) == 0)
                continue;
            var repeatable = usage?.NamedArguments.Any(x => x.Key == "AllowMultiple" && x.Value.Value is true) == true;
            if (repeatable || !methodAttributes.Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, type)))
                yield return attribute;
        }
        foreach (var attribute in methodAttributes) yield return attribute;
    }

    private static string Unique(string name, HashSet<string> names)
    {
        while (!names.Add(name)) name = "_" + name;
        return name;
    }

    private static string Attributes(IEnumerable<AttributeData> attributes) =>
        string.Concat(attributes.Select(a => RouteGenerator.FormatAttribute(a) + " "));

    private static string[] Placeholders(string path) => Regex.Matches(path, @"\{([^{}]+)\}").Select(m => m.Groups[1].Value).ToArray();

    private static void Emit(StringBuilder output, INamedTypeSymbol type, RecordDeclarationSyntax declaration, AttributeData route)
    {
        var path = Argument(route, 0);
        var group = route.NamedArguments.FirstOrDefault(p => p.Key == "Group").Value.Value as string;
        if (!TemplateGenerator.Types.DerivesFrom(type, "Hyper.Page") || type.ContainingType is not null || type.IsGenericType || type.IsAbstract ||
            !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
            throw new ArgumentException($"{type.Name} must be a concrete, non-generic, top-level partial Page record.");

        var primary = type.InstanceConstructors.FirstOrDefault(c =>
            c.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is RecordDeclarationSyntax));
        var pageParameters = primary?.Parameters.ToArray() ?? [];
        var keys = Placeholders(path);
        if (!path.StartsWith('/') || keys.Length != pageParameters.Length ||
            keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != keys.Length ||
            pageParameters.Any(p => p.HasExplicitDefaultValue || !RouteGenerator.IsRequiredRouteType(p.Type) ||
                !keys.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
            throw new ArgumentException($"{type.Name} must have one required positional parameter for each placeholder in its page path.");

        var methods = type.GetMembers().OfType<IMethodSymbol>().ToArray();
        var loads = Operations(methods, Load);
        var commands = Operations(methods, Command);
        if (loads.Select(l => l.Member).Distinct(StringComparer.Ordinal).Count() != loads.Length)
            throw new ArgumentException($"{type.Name} must have one load per region.");
        var regionMembers = loads.SelectMany(l => new[] { l.Member, "Refresh" + l.Member }).Append("__page")
            .ToHashSet(StringComparer.Ordinal);
        if (regionMembers.Count != loads.Length * 2 + 1)
            throw new ArgumentException($"{type.Name} has overlapping region and refresh names.");
        var generated = new[] { "Route", "Regions", "PageRegions", "PageEntry" }
            .Concat(loads.SelectMany(l => new[] { $"__load{l.Member}", $"__{l.Member}Region", $"__Load{l.Member}Route" }))
            .Concat(commands.Select(c => $"__{c.Method.Name}Route"));
        foreach (var member in generated)
            if (type.GetMembers(member).Any())
                throw new ArgumentException($"{type.Name}.{member} conflicts with a generated page member.");
        if (pageParameters.Any(p => p.Name == "Handle"))
            throw new ArgumentException($"{type.Name} cannot use Handle as a page route parameter.");
        foreach (var load in loads)
        {
            if (Type(load.Method.ReturnType) != $"{Task}<{Framework}Widget>" ||
                load.Method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams || p.HasExplicitDefaultValue ||
                    p.GetAttributes().Any(a => !IsService(a))) ||
                load.Method.GetAttributes().Any(IsAuthorization))
                throw new InvalidOperationDeclaration(load.Method, $"Load {load.Method.Name} must return Task<Widget> and take services, request parameters or CancellationToken. Apply access policies to the page.");
        }
        foreach (var command in commands)
        {
            if (!loads.Any(l => l.Region == command.Region) ||
                command.Method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams))
                throw new InvalidOperationDeclaration(command.Method, $"Command {command.Method.Name} must name a declared region and use ordinary parameters.");
            if (!regionMembers.Add(command.Method.Name))
                throw new InvalidOperationDeclaration(command.Method, $"Command {command.Method.Name} conflicts with a generated region action name.");
            if (!RouteGenerator.IsSupportedReturn(command.Method.ReturnType, out _))
                throw new InvalidOperationDeclaration(command.Method, $"Command {command.Method.Name} must return Page, Patch, IResult, an async result, or IAsyncEnumerable<Patch>.");
        }

        var text = new StringBuilder();
        var hasNamespace = !type.ContainingNamespace.IsGlobalNamespace;
        if (hasNamespace) text.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        var pageName = Identifier(type.Name);
        text.Append("partial record ").Append(pageName).AppendLine(" {");
        var pageDeclaration = string.Join(", ", pageParameters.Select(p => $"{Type(p.Type)} {Identifier(p.Name)}"));
        string PageArguments(string routeName) => string.Join(", ", pageParameters.Select(p => routeName + "." + Identifier(p.Name)));
        var thisArguments = string.Join(", ", pageParameters.Select(p => "this." + Identifier(p.Name)));
        var pageAttributes = EndpointAttributes(type.GetAttributes(), []).ToArray();
        string Route(string template) => $"[{Framework}RouteAttribute({Literal(template)}{(group is null ? "" : $", Group = {Literal(group)}")})]";

        text.AppendLine($"public {Framework}IRoute Route => new PageEntry({thisArguments});");
        text.AppendLine($"private readonly record struct PageRegions({pageName} __page) {{");
        foreach (var load in loads)
        {
            text.AppendLine($"public {Framework}PageRegion {load.Member} => __page.__{load.Member}Region();");
            text.AppendLine($"public {Framework}Expr Refresh{load.Member}() => this.{load.Member}.Refresh();");
        }
        foreach (var command in commands)
        {
            var suffix = CommandPath(command);
            var routeParameters = CommandParameters(command, suffix, pageParameters);
            var declarationText = string.Join(", ", routeParameters.Select(p => $"{Type(p.Type)} {Identifier(p.Name)}"));
            var commandArguments = Join(string.Join(", ", pageParameters.Select(p => "this.__page." + Identifier(p.Name))),
                string.Join(", ", routeParameters.Select(p => Identifier(p.Name))));
            text.AppendLine($"public {Framework}Expr {Identifier(command.Method.Name)}({declarationText}) => this.{command.Member}.Command(new __{command.Method.Name}Route({commandArguments}));");
        }
        text.AppendLine("}");
        text.AppendLine("private PageRegions Regions => new(this);");

        var services = new List<IParameterSymbol>();
        var bindings = new List<string>();
        for (var index = 0; index < loads.Length; index++)
        {
            var load = loads[index];
            var method = Identifier(load.Method.Name);
            var field = $"__load{load.Member}";
            var loader = $"global::System.Func<global::System.Threading.CancellationToken, {Task}<{Framework}Widget>>";
            var bound = new List<string>();
            foreach (var parameter in load.Method.Parameters)
            {
                if (IsToken(parameter))
                {
                    bound.Add("__ct");
                    continue;
                }
                var argument = $"__service{services.Count}";
                services.Add(parameter);
                bound.Add(argument);
            }
            bindings.Add($"{field}.Add(page, __ct => page.{method}({string.Join(", ", bound)}));");
            text.AppendLine($"private static readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<{pageName}, {loader}> {field} = new();");
            text.AppendLine($"private {Framework}PageRegion __{load.Member}Region() => new(Route.Url + {Literal(":" + load.Region)}, new __Load{load.Member}Route({thisArguments}), {field}.TryGetValue(this, out var loader) ? loader : null);");

            var loadPath = path.TrimEnd('/') + "/_regions/" + load.Region;
            var refreshParameters = string.Join(", ", load.Method.Parameters.Select(p => IsToken(p)
                ? $"{Type(p.Type)} {Identifier(p.Name)}"
                : Service(p, Identifier(p.Name))));
            var refreshArguments = string.Join(", ", load.Method.Parameters.Select(p => Identifier(p.Name)));
            text.AppendLine(Route("GET " + loadPath));
            text.AppendLine($"internal sealed partial record __Load{load.Member}Route({pageDeclaration}) {{");
            var used = load.Method.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var routeName = Unique("__route", used);
            var local = Unique("__page", used);
            var loadAttributes = EndpointAttributes(pageAttributes, load.Method.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() != Load));
            text.AppendLine($"{Attributes(loadAttributes)}public static async {Task}<{Framework}Patch> Handle(__Load{load.Member}Route {routeName}{Tail(refreshParameters)}) {{");
            text.AppendLine($"var {local} = new {pageName}({PageArguments(routeName)});");
            text.AppendLine($"return {local}.Regions.{load.Member}.Replace(await {local}.{method}({refreshArguments}));");
            text.AppendLine("} }");
        }

        text.AppendLine(Route("GET " + path));
        text.AppendLine($"internal sealed partial record PageEntry({pageDeclaration}) {{");
        var entryServices = services.Select((p, i) => Service(p, $"__service{i}"));
        text.AppendLine($"{Attributes(pageAttributes)}public static {pageName} Handle(PageEntry route{Tail(string.Join(", ", entryServices))}) {{");
        text.AppendLine($"var page = new {pageName}({PageArguments("route")});");
        foreach (var binding in bindings) text.AppendLine(binding);
        text.AppendLine("return page;");
        text.AppendLine("} }");

        foreach (var command in commands)
        {
            var suffix = CommandPath(command);
            var routeParameters = CommandParameters(command, suffix, pageParameters);
            var recordParameters = Join(pageDeclaration, string.Join(", ", routeParameters.Select(p => $"{Type(p.Type)} {Identifier(p.Name)}")));
            var used = command.Method.Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var routeName = Unique("__route", used);
            var serviceNames = services.Select((_, i) => Unique($"__service{i}", used)).ToArray();
            var handlerParameters = string.Join(", ", services.Select((p, i) => Service(p, serviceNames[i]))
                .Concat(command.Method.Parameters.Where(p => !routeParameters.Contains(p)).Select(RouteGenerator.FormatParameter)));
            var commandArguments = string.Join(", ", command.Method.Parameters.Select(p =>
                routeParameters.Contains(p) ? routeName + "." + Identifier(p.Name) : Identifier(p.Name)));
            var commandAttributes = command.Method.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() != Command).ToArray();
            var endpointAttributes = Attributes(EndpointAttributes(pageAttributes, commandAttributes));
            text.AppendLine(Route(suffix.Verb + " " + path.TrimEnd('/') + (suffix.Path == "/" && path != "/" ? "" : suffix.Path)));
            text.AppendLine($"internal sealed partial record __{command.Method.Name}Route({recordParameters}) {{");
            text.AppendLine($"{endpointAttributes}public static {Type(command.Method.ReturnType)} Handle(__{command.Method.Name}Route {routeName}{Tail(handlerParameters)}) =>");
            // The command may return this page or patch one of its fragments. Bind the same deferred loaders
            // as the entry endpoint so either path can render the page in this request.
            text.AppendLine($"PageEntry.Handle(new PageEntry({PageArguments(routeName)}){Tail(string.Join(", ", serviceNames))}).{Identifier(command.Method.Name)}({commandArguments});");
            text.AppendLine("}");
        }
        text.AppendLine("}");
        if (hasNamespace) text.AppendLine("}");
        output.Append(text);
    }

    private static Operation[] Operations(IMethodSymbol[] methods, string attribute)
    {
        var operations = new List<Operation>();
        foreach (var method in methods)
        {
            if (Attribute(method, attribute) is not { } marker) continue;
            var region = Argument(marker, 0);
            if (!Regex.IsMatch(region, @"^[a-zA-Z][a-zA-Z0-9]*$") || method.IsStatic || method.IsGenericMethod)
                throw new InvalidOperationDeclaration(method, $"{method.Name} must be an instance method and name an alphanumeric region starting with a letter.");
            operations.Add(new Operation(method, marker, region, Member(region)));
        }
        if (operations.Select(o => o.Method.Name).Distinct(StringComparer.Ordinal).Count() != operations.Count)
            throw new ArgumentException("Page lifecycle methods must have distinct names.");
        return [.. operations];
    }

    private static (string Verb, string Path) CommandPath(Operation command)
    {
        var route = Argument(command.Attribute, 1).Split(' ', 2);
        if (route is not [var verb, var path] || verb is not ("POST" or "PUT" or "PATCH" or "DELETE") || !path.StartsWith('/'))
            throw new InvalidOperationDeclaration(command.Method, $"Command {command.Method.Name} needs a write verb and a path relative to the page.");
        return (verb, path);
    }

    private static IParameterSymbol[] CommandParameters(Operation command, (string Verb, string Path) suffix, IParameterSymbol[] pageParameters)
    {
        var keys = Placeholders(suffix.Path);
        var parameters = command.Method.Parameters.Where(p => keys.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (keys.Length != parameters.Length || parameters.Any(p => p.HasExplicitDefaultValue || p.Name == "Handle" ||
                !RouteGenerator.IsRequiredRouteType(p.Type) || p.GetAttributes().Length > 0 || pageParameters.Any(other => other.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationDeclaration(command.Method, $"Command {command.Method.Name} needs a distinct, required parameter for each command path placeholder.");
        return parameters;
    }

    private static string Service(IParameterSymbol parameter, string name)
    {
        var attributes = parameter.GetAttributes().Where(IsService).ToArray();
        var binding = attributes.Length != 0 ? Attributes(attributes) : IsRequestParameter(parameter) ? "" : FromServices;
        return binding + Type(parameter.Type) + " " + name;
    }

    private static string Tail(string text) => text.Length == 0 ? "" : ", " + text;
    private static string Join(string first, string second) => first.Length == 0 ? second : first + Tail(second);
}
