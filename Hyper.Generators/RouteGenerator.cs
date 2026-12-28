using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hyper.Generators;

/// <summary>
/// Turns <c>partial record</c> types that carry <c>[Route("VERB /template")]</c> into typed routes. For each record it
/// generates an implementation of <c>Hyper.IRoute</c> with the verb and escaped URL. The prebuild tool also
/// opts into <c>GeneratedRoutes.MapRoutes</c>, which lets ASP.NET bind parameters before calling each <c>Handle</c>.
/// </summary>
[Generator]
public sealed class RouteGenerator : IIncrementalGenerator
{
    private const string AttributeName = "Hyper.RouteAttribute";

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, "Hyper", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NotPartial = Error(
        "HWR100", "Route record isn't partial",
        "Route record {0} and every type that contains it must be declared partial");

    private static readonly DiagnosticDescriptor NoHandle = Error(
        "HWR101", "Route has no Handle method",
        "Route record {0} has no Handle method. Add a static Handle method, or set External = true");

    private static readonly DiagnosticDescriptor ExternalWithHandle = Error(
        "HWR102", "External route has a Handle method",
        "External route record {0} must not declare a Handle method, because another server handles the route");

    private static readonly DiagnosticDescriptor ManyHandles = Error(
        "HWR103", "Route has more than one Handle method",
        "Route record {0} declares more than one method called Handle");

    private static readonly DiagnosticDescriptor BadHandleShape = Error(
        "HWR104", "Handle doesn't take the route record first",
        "Handle of route record {0} must be a static method whose first parameter is {0}");

    private static readonly DiagnosticDescriptor BadReturn = Error(
        "HWR105", "Handle returns an unsupported type",
        "Handle of route record {0} returns {1}. Return Page, Patch, IResult, a Task or ValueTask of those, or IAsyncEnumerable<Patch>");

    private static readonly DiagnosticDescriptor UnknownPlaceholder = Error(
        "HWR106", "Placeholder has no property",
        "The template of route record {0} has the placeholder {{{1}}}, but the record has no property with that name. Add a positional property named {1}, or correct the placeholder spelling");

    private static readonly DiagnosticDescriptor BadProperty = Error(
        "HWR107", "Route property isn't supported",
        "Property {1} of route record {0} {2}");

    internal static readonly DiagnosticDescriptor DuplicateRoute = Error(
        "HWR108", "Two routes have the same verb and template",
        "Route record {0} has the same verb and template as {1}");

    private static readonly DiagnosticDescriptor BadPattern = Error(
        "HWR109", "Route pattern isn't valid",
        "The pattern of route record {0} isn't valid: {1}");

    private static readonly DiagnosticDescriptor NotAccessible = Error(
        "HWR110", "Route isn't accessible",
        "{0} must be at least internal, because the generated endpoint refers to it");

    private static readonly DiagnosticDescriptor EmptyGroup = Error(
        "HWR111", "Route group is empty",
        "The group of route record {0} must not be empty or white space. Remove it to map the route without a group");

    private static readonly DiagnosticDescriptor[] Descriptors =
    [
        NotPartial, NoHandle, ExternalWithHandle, ManyHandles, BadHandleShape, BadReturn, UnknownPlaceholder,
        BadProperty, DuplicateRoute, BadPattern, NotAccessible, EmptyGroup,
    ];

    private static readonly SymbolDisplayFormat Plain = SymbolDisplayFormat.FullyQualifiedFormat;

    private static readonly SymbolDisplayFormat Annotated =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private const string Invariant = "global::System.Globalization.CultureInfo.InvariantCulture";

    private readonly bool emitEndpoints;

    public RouteGenerator() : this(false) { }

    private readonly bool exposeRoutes;

    internal RouteGenerator(bool emitEndpoints, bool exposeRoutes = false)
    {
        this.emitEndpoints = emitEndpoints;
        this.exposeRoutes = exposeRoutes;
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var routes = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeName,
            static (node, _) => node is RecordDeclarationSyntax,
            (ctx, ct) => Analyze(ctx, emitEndpoints, ct));

        context.RegisterSourceOutput(routes, static (spc, route) =>
        {
            foreach (var diagnostic in route.Diagnostics.Items)
                spc.ReportDiagnostic(diagnostic.ToDiagnostic());
            if (route.Source is not null)
                spc.AddSource(route.HintName, SourceText.From(route.Source, Encoding.UTF8));
        });

        var assemblyName = context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName ?? "");
        context.RegisterSourceOutput(routes.Collect().Combine(assemblyName),
            (spc, item) => EmitMap(spc, item.Left, emitEndpoints, exposeRoutes ? item.Right : null));
    }

    // ---- Models. Only plain values, so that incremental caching works. ----

    private sealed record LocationInfo(string Path, TextSpan Span, LinePositionSpan LineSpan)
    {
        public static LocationInfo? From(Location? location) =>
            location?.SourceTree is { } tree
                ? new LocationInfo(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span)
                : null;

        public Location ToLocation() => Location.Create(Path, Span, LineSpan);
    }

    private sealed record DiagnosticInfo(string Id, LocationInfo? Location, EquatableArray<string> Args)
    {
        public Diagnostic ToDiagnostic() =>
            Diagnostic.Create(Descriptors.First(d => d.Id == Id), Location?.ToLocation(), Args.Items.Select(a => (object)a).ToArray());
    }

    /// <summary>What the generator knows about one route record.</summary>
    /// <param name="Key">The verb and the template with placeholders blanked, or null when the pattern is invalid.</param>
    /// <param name="Group">The name of the group that maps the route, or null for the routes that have no group.</param>
    /// <param name="Source">The partial declaration, or null when the record has errors.</param>
    /// <param name="Map">The statement that maps the route, or null for external routes and records with errors.</param>
    private sealed record RouteModel(
        string HintName, string TypeName, string? Key, string? Group, string? Source, string? Map,
        LocationInfo? Location, EquatableArray<DiagnosticInfo> Diagnostics);

    private readonly struct EquatableArray<T>(ImmutableArray<T> items) : IEquatable<EquatableArray<T>>
    {
        public ImmutableArray<T> Items => items.IsDefault ? ImmutableArray<T>.Empty : items;

        public bool Equals(EquatableArray<T> other)
        {
            var (a, b) = (Items, other.Items);
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
                if (!EqualityComparer<T>.Default.Equals(a[i], b[i])) return false;
            return true;
        }

        public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

        public override int GetHashCode()
        {
            var hash = 17;
            foreach (var item in Items) hash = hash * 31 + (item is null ? 0 : EqualityComparer<T>.Default.GetHashCode(item));
            return hash;
        }
    }

    private enum Kind { Text, Bool, Char, Number, Iso, DateTime, Enum }

    /// <summary>One positional parameter of the record, which is one property of the route.</summary>
    private sealed class Prop(IParameterSymbol symbol, Kind kind, bool nullable)
    {
        public string Name { get; } = symbol.Name;
        public string Code { get; } = Escape(symbol.Name);
        public Kind Kind { get; } = kind;
        public bool IsNullable { get; } = nullable;
        /// <summary>True when the property can be null, so that the URL skips it when it is null.</summary>
        public bool CanBeNull { get; } = nullable || !symbol.Type.IsValueType;
        public LocationInfo? Location { get; } = LocationInfo.From(symbol.Locations.FirstOrDefault());
        public string TypeText { get; } = symbol.Type.ToDisplayString(Annotated);
        public string? Default { get; } = symbol.HasExplicitDefaultValue ? FormatDefault(symbol) : null;
        public string? Placeholder { get; set; }
    }

    private sealed record Segment(string Text, bool IsPlaceholder);

    // ---- Analysis ----

    private static RouteModel Analyze(GeneratorAttributeSyntaxContext ctx, bool emitEndpoints, CancellationToken ct)
    {
        var type = (INamedTypeSymbol)ctx.TargetSymbol;
        var attribute = ctx.Attributes[0];
        var decl = (RecordDeclarationSyntax)ctx.TargetNode;
        var typeLocation = LocationInfo.From(decl.Identifier.GetLocation());
        var name = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var fullName = type.ToDisplayString(Plain);
        var hintName = (fullName.StartsWith("global::", StringComparison.Ordinal) ? fullName["global::".Length..] : fullName) + ".Route.g.cs";
        var diagnostics = new List<DiagnosticInfo>();
        var patternLocation = attribute.ApplicationSyntaxReference?.GetSyntax(ct) is AttributeSyntax routeAttribute
            ? LocationInfo.From(routeAttribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression.GetLocation())
            : null;

        void Report(string id, LocationInfo? location, params string[] args) =>
            diagnostics.Add(new DiagnosticInfo(id, location ?? typeLocation, new EquatableArray<string>([.. args])));

        var pattern = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;
        var external = attribute.NamedArguments.Any(n => n.Key == "External" && n.Value.Value is true);
        var group = attribute.NamedArguments.FirstOrDefault(n => n.Key == "Group").Value.Value as string;
        if (group is not null && string.IsNullOrWhiteSpace(group)) Report("HWR111", null, name);

        // The pattern.
        string? key = null;
        string verb = "";
        var segments = new List<Segment>();
        string template = "";
        if (ParsePattern(pattern, out verb, out template, segments) is { } patternError)
            Report("HWR109", null, name, patternError);
        else
            key = verb + " " + string.Concat(segments.Select(s => s.IsPlaceholder ? "{}" : s.Text)).ToLowerInvariant();

        // The containing types: partial and at least internal.
        var chain = new List<INamedTypeSymbol>();
        var declaredInTypeOrNamespace = true;
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
        {
            chain.Insert(0, t);
            if (t.ContainingType is null && t.ContainingSymbol is not INamespaceSymbol) declaredInTypeOrNamespace = false;
        }

        if (!declaredInTypeOrNamespace
            || chain.Any(t => t.DeclaringSyntaxReferences
                .Select(r => r.GetSyntax(ct))
                .OfType<TypeDeclarationSyntax>()
                .Any(d => !d.Modifiers.Any(SyntaxKind.PartialKeyword))))
            Report("HWR100", null, name);

        foreach (var t in chain)
            if (!IsAtLeastInternal(t.DeclaredAccessibility))
            {
                Report("HWR110", null, t.Equals(type, SymbolEqualityComparer.Default) ? $"Route record {name}" : $"{t.Name}, which contains route record {name},");
                break;
            }

        // The properties: the positional parameters of the record.
        var primary = type.InstanceConstructors.FirstOrDefault(c =>
            c.DeclaringSyntaxReferences.Any(r => r.GetSyntax(ct) is RecordDeclarationSyntax { ParameterList: not null }));
        var props = new List<Prop>();
        var unsupported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in primary?.Parameters ?? [])
        {
            var kind = Classify(parameter.Type, out var nullable);
            if (kind is null)
            {
                unsupported.Add(parameter.Name);
                Report("HWR107", LocationInfo.From(parameter.Locations.FirstOrDefault()), name, parameter.Name,
                    $"has the unsupported type {parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}");
                continue;
            }

            props.Add(new Prop(parameter, kind.Value, nullable));
        }

        foreach (var segment in segments.Where(s => s.IsPlaceholder))
        {
            var match = props.FirstOrDefault(p => p.Placeholder is null && string.Equals(p.Name, segment.Text, StringComparison.OrdinalIgnoreCase));
            if (match is not null) match.Placeholder = segment.Text;
            else if (!unsupported.Contains(segment.Text)) Report("HWR106", patternLocation, name, segment.Text);
        }

        foreach (var prop in props)
        {
            if (prop.Placeholder is not null && prop.IsNullable)
                Report("HWR107", prop.Location, name, prop.Name, "is a template placeholder, so it can't be nullable");
            else if (prop.Placeholder is null && !prop.IsNullable && prop.Default is null)
                Report("HWR107", prop.Location, name, prop.Name, "is a query parameter, so it must be nullable or have a default value");
        }

        // The Handle method.
        var handles = type.GetMembers("Handle").OfType<IMethodSymbol>().Where(m => m.MethodKind == MethodKind.Ordinary).ToList();
        IMethodSymbol? handle = null;
        var stream = false;
        if (external)
        {
            if (handles.Count > 0) Report("HWR102", LocationInfo.From(handles[0].Locations.FirstOrDefault()), name);
        }
        else if (handles.Count == 0) Report("HWR101", null, name);
        else if (handles.Count > 1) Report("HWR103", LocationInfo.From(handles[1].Locations.FirstOrDefault()), name);
        else
        {
            handle = handles[0];
            var handleLocation = LocationInfo.From(handle.Locations.FirstOrDefault());
            if (!handle.IsStatic
                || handle.Parameters.Length == 0
                || !SymbolEqualityComparer.Default.Equals(handle.Parameters[0].Type, type))
                Report("HWR104", handleLocation, name);
            if (!IsAtLeastInternal(handle.DeclaredAccessibility))
                Report("HWR110", handleLocation, $"Handle of route record {name}");
            if (!IsSupportedReturn(handle.ReturnType, out stream))
                Report("HWR105", handleLocation, name, handle.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        }

        string? source = null, map = null;
        if (diagnostics.Count == 0)
        {
            source = EmitRecord(type, chain, verb, segments, props);
            if (emitEndpoints && !external) map = EmitMapping(type, verb, template, props, handle!, stream);
        }

        return new RouteModel(hintName, name, key, group, source, map, typeLocation, new EquatableArray<DiagnosticInfo>([.. diagnostics]));
    }

    private static bool IsAtLeastInternal(Accessibility accessibility) =>
        accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    internal static string? RouteKeyOfPattern(string? pattern)
    {
        var segments = new List<Segment>();
        return ParsePattern(pattern, out var verb, out _, segments) is null
            ? verb + " " + string.Concat(segments.Select(s => s.IsPlaceholder ? "{}" : s.Text)).ToLowerInvariant()
            : null;
    }

    /// <summary>Returns the reason that the pattern isn't valid, or null after it fills <paramref name="segments"/>.</summary>
    private static string? ParsePattern(string? pattern, out string verb, out string template, List<Segment> segments)
    {
        verb = template = "";
        if (pattern is null) return "it must be a string";
        var space = pattern.IndexOf(' ');
        if (space < 0) return "it needs a verb, one space and a template, such as \"GET /todos\"";
        verb = pattern[..space];
        template = pattern[(space + 1)..];
        if (verb is not ("GET" or "POST" or "PUT" or "PATCH" or "DELETE"))
            return $"the verb \"{verb}\" isn't GET, POST, PUT, PATCH or DELETE";
        if (!template.StartsWith("/", StringComparison.Ordinal)) return "the template must start with /";
        if (template.Contains('?')) return "the template must not contain a query string, because properties that aren't placeholders become query parameters";

        var literal = new StringBuilder();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < template.Length; i++)
        {
            var c = template[i];
            if (c == '}') return "the template has a } without a matching {";
            if (c != '{')
            {
                literal.Append(c);
                continue;
            }

            var end = template.IndexOf('}', i);
            if (end < 0) return "the template has a { without a matching }";
            var placeholder = template.Substring(i + 1, end - i - 1);
            if (placeholder.StartsWith("*", StringComparison.Ordinal)) return $"the catch-all placeholder {{{placeholder}}} isn't supported";
            if (!IsPlainName(placeholder)) return $"the placeholder {{{placeholder}}} must be a plain property name, without constraints or defaults";
            if (!names.Add(placeholder)) return $"the placeholder {{{placeholder}}} appears twice";
            if (literal.Length > 0) segments.Add(new Segment(literal.ToString(), false));
            literal.Clear();
            segments.Add(new Segment(placeholder, true));
            i = end;
        }

        if (literal.Length > 0) segments.Add(new Segment(literal.ToString(), false));
        return null;
    }

    private static bool IsPlainName(string text)
    {
        if (text.Length == 0 || !(char.IsLetter(text[0]) || text[0] == '_')) return false;
        return text.All(c => char.IsLetterOrDigit(c) || c == '_');
    }

    internal static bool IsSupportedReturn(ITypeSymbol type, out bool stream)
    {
        stream = false;
        if (type is INamedTypeSymbol { IsGenericType: true } named)
        {
            var definition = named.OriginalDefinition;
            if (IsNamed(definition, "System.Collections.Generic", "IAsyncEnumerable"))
            {
                stream = IsNamed(named.TypeArguments[0], "Hyper", "Patch");
                return stream;
            }

            if (IsNamed(definition, "System.Threading.Tasks", "Task") || IsNamed(definition, "System.Threading.Tasks", "ValueTask"))
                return ImplementsResult(named.TypeArguments[0]);
        }

        return ImplementsResult(type);
    }

    private static bool ImplementsResult(ITypeSymbol type) =>
        IsNamed(type, "Microsoft.AspNetCore.Http", "IResult")
        || type.AllInterfaces.Any(i => IsNamed(i, "Microsoft.AspNetCore.Http", "IResult"));

    private static bool IsNamed(ITypeSymbol type, string ns, string name) =>
        type.Name == name && type.ContainingNamespace?.ToDisplayString() == ns;

    private static ITypeSymbol Unwrap(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named ? named.TypeArguments[0] : type;

    internal static bool IsRequiredRouteType(ITypeSymbol type) => Classify(type, out var nullable) is not null && !nullable;

    internal static bool IsSupportedQueryType(ITypeSymbol type, bool hasDefault) =>
        Classify(type, out var nullable) is not null && (nullable || hasDefault);

    internal static string? FormatUrlSegment(ITypeSymbol type, string expression)
    {
        var kind = Classify(type, out _);
        if (kind is null) return null;
        var formatted = kind.Value switch
        {
            Kind.Text => expression,
            Kind.Bool => $"({expression} ? \"true\" : \"false\")",
            Kind.Char or Kind.Enum => $"{expression}.ToString()",
            Kind.Iso or Kind.DateTime => $"{expression}.ToString(\"O\", {Invariant})",
            _ => $"{expression}.ToString(null, {Invariant})",
        };
        return $"global::System.Uri.EscapeDataString({formatted})";
    }

    /// <summary>Returns how the type is formatted, or null when route properties can't have the type.</summary>
    private static Kind? Classify(ITypeSymbol type, out bool nullable)
    {
        var underlying = Unwrap(type);
        nullable = !ReferenceEquals(underlying, type) || type.NullableAnnotation == NullableAnnotation.Annotated;
        if (underlying.TypeKind == TypeKind.Enum) return Kind.Enum;
        switch (underlying.SpecialType)
        {
            case SpecialType.System_String: return Kind.Text;
            case SpecialType.System_Boolean: return Kind.Bool;
            case SpecialType.System_Char: return Kind.Char;
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_IntPtr:
            case SpecialType.System_UIntPtr:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
                return Kind.Number;
            case SpecialType.System_DateTime: return Kind.DateTime;
        }

        if (underlying.ContainingNamespace?.ToDisplayString() != "System") return null;
        return underlying.Name switch
        {
            "Guid" or "Int128" or "UInt128" => Kind.Number,
            "DateOnly" or "TimeOnly" or "DateTimeOffset" => Kind.Iso,
            _ => null,
        };
    }

    // ---- Code for one record ----

    private static string EmitRecord(
        INamedTypeSymbol type, List<INamedTypeSymbol> chain, string verb, List<Segment> segments, List<Prop> props)
    {
        var body = new List<string>
        {
            $"public string Method => \"{verb}\";",
            "",
        };
        body.AddRange(UrlMembers(segments, props));

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable");
        sb.AppendLine();
        if (!type.ContainingNamespace.IsGlobalNamespace)
            sb.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(";").AppendLine();

        for (var depth = 0; depth < chain.Count; depth++)
        {
            var indent = new string(' ', depth * 4);
            var t = chain[depth];
            sb.Append(indent).Append(AccessibilityText(t.DeclaredAccessibility)).Append(" partial ").Append(KindText(t)).Append(' ').Append(Escape(t.Name));
            if (depth == chain.Count - 1) sb.Append(" : global::Hyper.IRoute");
            sb.AppendLine();
            sb.Append(indent).AppendLine("{");
        }

        var bodyIndent = new string(' ', chain.Count * 4);
        foreach (var line in body)
        {
            if (line.Length > 0) sb.Append(bodyIndent).Append(line);
            sb.AppendLine();
        }

        for (var depth = chain.Count - 1; depth >= 0; depth--)
            sb.Append(new string(' ', depth * 4)).AppendLine("}");
        return sb.ToString();
    }

    private static string AccessibilityText(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => "internal",
    };

    private static string KindText(INamedTypeSymbol type) => type.TypeKind switch
    {
        TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
        TypeKind.Interface => "interface",
        _ => type.IsRecord ? "record" : "class",
    };

    private static string Escape(string identifier) =>
        SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None ? "@" + identifier : identifier;

    private static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);

    private static string Escaped(string text) => Uri.EscapeDataString(text);

    /// <summary>The query key of a property: its name with the first letter in lower case.</summary>
    private static string QueryKey(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];

    /// <summary>The formatted text of a value, before it is escaped.</summary>
    private static string FormatValue(Prop prop, string expression) => prop.Kind switch
    {
        Kind.Text => expression,
        Kind.Bool => $"({expression} ? \"true\" : \"false\")",
        Kind.Char or Kind.Enum => $"{expression}.ToString()",
        Kind.Iso or Kind.DateTime => $"{expression}.ToString(\"O\", {Invariant})",
        _ => $"{expression}.ToString(null, {Invariant})",
    };

    private static string Encoded(Prop prop, string expression) =>
        $"global::System.Uri.EscapeDataString({FormatValue(prop, expression)})";

    private static IEnumerable<string> UrlMembers(List<Segment> segments, List<Prop> props)
    {
        var query = props.Where(p => p.Placeholder is null).ToList();

        var path = new List<string>();
        foreach (var segment in segments)
        {
            if (!segment.IsPlaceholder) path.Add(Literal(segment.Text));
            else path.Add(Encoded(props.First(p => p.Placeholder == segment.Text), "this." + props.First(p => p.Placeholder == segment.Text).Code));
        }

        if (query.Count == 0)
        {
            yield return path.Count == 1 && path[0].StartsWith("\"", StringComparison.Ordinal)
                ? $"public string Url => {path[0]};"
                : $"public string Url => string.Concat({string.Join(", ", path)});";
            yield break;
        }

        yield return "public string Url";
        yield return "{";
        yield return "    get";
        yield return "    {";
        yield return "        var url = new global::System.Text.StringBuilder();";
        foreach (var part in path)
            yield return $"        url.Append({part});";
        yield return "        var separator = '?';";
        var index = 0;
        foreach (var prop in query)
        {
            var access = "this." + prop.Code;
            var value = access;
            var indent = "        ";
            var nullable = prop.CanBeNull;
            if (nullable)
            {
                value = "value" + index++;
                yield return $"        if ({access} is {{ }} {value})";
                yield return "        {";
                indent = "            ";
            }

            yield return $"{indent}url.Append(separator).Append({Literal(Escaped(QueryKey(prop.Name)) + "=")}).Append({Encoded(prop, value)});";
            yield return $"{indent}separator = '&';";
            if (nullable) yield return "        }";
        }

        yield return "        return url.ToString();";
        yield return "    }";
        yield return "}";
    }

    // ---- Code for the mapping ----

    private static string EmitMapping(INamedTypeSymbol type, string verb, string template, List<Prop> props, IMethodSymbol handle, bool stream)
    {
        var method = verb switch
        {
            "GET" => "MapGet",
            "POST" => "MapPost",
            "PUT" => "MapPut",
            "PATCH" => "MapPatch",
            _ => "MapDelete",
        };
        var typeName = type.ToDisplayString(Plain);
        var names = new HashSet<string>(handle.Parameters.Skip(1).Select(p => p.Name), StringComparer.Ordinal);
        var required = new List<string>();
        var optional = new List<string>();
        var handlerArguments = new List<string>(handle.Parameters.Length);

        var recordArguments = new string[props.Count];
        for (var i = 0; i < props.Count; i++)
        {
            var prop = props[i];
            var name = "p" + i.ToString(CultureInfo.InvariantCulture);
            while (!names.Add(name)) name = "_" + name;
            recordArguments[i] = name;

            var source = prop.Placeholder is null ? "FromQuery" : "FromRoute";
            var key = Literal(prop.Placeholder ?? QueryKey(prop.Name));
            var declaration = $"[global::Microsoft.AspNetCore.Mvc.{source}Attribute(Name = {key})] {prop.TypeText} {name}";
            if (prop.Default is { } value) optional.Add($"{declaration} = {value}");
            else required.Add(declaration);
        }

        foreach (var parameter in handle.Parameters.Skip(1))
        {
            handlerArguments.Add(Escape(parameter.Name));
            (parameter.HasExplicitDefaultValue ? optional : required).Add(FormatParameter(parameter));
        }

        // The lambda must put optional parameters last. The two calls still use declaration order.
        var parameters = string.Join(", ", required.Concat(optional));
        handlerArguments.Insert(0, $"new {typeName}({string.Join(", ", recordArguments)})");
        var call = $"{typeName}.Handle({string.Join(", ", handlerArguments)})";
        var body = stream ? $"global::Hyper.Patch.Stream(_ => {call})" : call;
        var attributes = string.Concat(
            handle.GetAttributes().Where(a => a.AttributeClass is not null).Select(a => FormatAttribute(a) + " ")
                .Concat(handle.GetReturnTypeAttributes().Where(a => a.AttributeClass is not null).Select(a => FormatAttribute(a, "return: ") + " ")));

        // RDG recognises the extension call. Casting keeps the Delegate overload when the lambda would fit RequestDelegate.
        return $"endpoints.{method}({Literal(template)}, (global::System.Delegate)({attributes}static ({parameters}) => {body}));";
    }

    internal static IEnumerable<string> EmitRouteUrlMembers(string verb, string template, IReadOnlyList<IParameterSymbol> parameters)
    {
        var segments = new List<Segment>();
        if (ParsePattern($"{verb} {template}", out _, out _, segments) is not null)
            return [];
        var props = new List<Prop>(parameters.Count);
        foreach (var p in parameters)
        {
            var kind = Classify(p.Type, out var nullable);
            if (kind is null) return [];
            props.Add(new Prop(p, kind.Value, nullable));
        }
        foreach (var segment in segments.Where(s => s.IsPlaceholder))
        {
            var match = props.FirstOrDefault(p => p.Placeholder is null && string.Equals(p.Name, segment.Text, StringComparison.OrdinalIgnoreCase));
            if (match is null) return [];
            match.Placeholder = segment.Text;
        }
        return [$"public string Method => \"{verb}\";", .. UrlMembers(segments, props)];
    }

    internal static string FormatParameter(IParameterSymbol parameter)
    {
        var sb = new StringBuilder();
        foreach (var attribute in parameter.GetAttributes())
        {
            // CancellationToken binding still applies, but the wrapper is not itself an async iterator.
            if (attribute.AttributeClass is { } type
                && !IsNamed(type, "System.Runtime.CompilerServices", "EnumeratorCancellationAttribute"))
                sb.Append(FormatAttribute(attribute)).Append(' ');
        }
        sb.Append(parameter.Type.ToDisplayString(Annotated)).Append(' ').Append(Escape(parameter.Name));
        if (parameter.HasExplicitDefaultValue) sb.Append(" = ").Append(FormatDefault(parameter));
        return sb.ToString();
    }

    internal static string FormatDefault(IParameterSymbol parameter)
    {
        var value = parameter.ExplicitDefaultValue;
        if (value is null) return parameter.Type.IsValueType && parameter.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T ? "default" : "null";
        var underlying = Unwrap(parameter.Type);
        var text = Primitive(value);
        return underlying.TypeKind == TypeKind.Enum ? $"({underlying.ToDisplayString(Plain)})({text})" : text;
    }

    /// <summary>A constant as C# source, with the suffix or cast that gives it back its own type.</summary>
    private static string Primitive(object value)
    {
        var invariant = CultureInfo.InvariantCulture;
        return value switch
        {
            string s => Literal(s),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool b => b ? "true" : "false",
            sbyte v => $"(sbyte){v.ToString(invariant)}",
            byte v => $"(byte){v.ToString(invariant)}",
            short v => $"(short){v.ToString(invariant)}",
            ushort v => $"(ushort){v.ToString(invariant)}",
            int v => v.ToString(invariant),
            uint v => v.ToString(invariant) + "U",
            long v => v.ToString(invariant) + "L",
            ulong v => v.ToString(invariant) + "UL",
            float v => float.IsFinite(v) ? v.ToString("R", invariant) + "F" : float.IsNaN(v) ? "float.NaN" : v > 0 ? "float.PositiveInfinity" : "float.NegativeInfinity",
            double v => double.IsFinite(v) ? v.ToString("R", invariant) + "D" : double.IsNaN(v) ? "double.NaN" : v > 0 ? "double.PositiveInfinity" : "double.NegativeInfinity",
            decimal v => v.ToString(invariant) + "M",
            _ => "default",
        };
    }

    internal static string FormatAttribute(AttributeData attribute, string target = "")
    {
        var arguments = attribute.ConstructorArguments.Select(FormatConstant)
            .Concat(attribute.NamedArguments.Select(n => $"{n.Key} = {FormatConstant(n.Value)}"));
        var list = string.Join(", ", arguments);
        return $"[{target}{attribute.AttributeClass!.ToDisplayString(Plain)}{(list.Length > 0 ? $"({list})" : "")}]";
    }

    internal static string FormatAttributeObject(AttributeData attribute)
    {
        var ctorArgs = string.Join(", ", attribute.ConstructorArguments.Select(FormatConstant));
        var namedArgs = string.Join(", ", attribute.NamedArguments.Select(n => $"{n.Key} = {FormatConstant(n.Value)}"));
        var init = namedArgs.Length > 0 ? $" {{ {namedArgs} }}" : "";
        return $"new {attribute.AttributeClass!.ToDisplayString(Plain)}({ctorArgs}){init}";
    }

    internal static string FormatConstant(TypedConstant constant)
    {
        if (constant.Kind == TypedConstantKind.Array)
        {
            if (constant.IsNull) return "null";
            var element = ((IArrayTypeSymbol)constant.Type!).ElementType.ToDisplayString(Plain);
            return $"new {element}[] {{ {string.Join(", ", constant.Values.Select(FormatConstant))} }}";
        }

        if (constant.IsNull) return "null";
        return constant.Kind switch
        {
            TypedConstantKind.Type => $"typeof({((ITypeSymbol)constant.Value!).ToDisplayString(Plain)})",
            TypedConstantKind.Enum => $"({constant.Type!.ToDisplayString(Plain)})({Primitive(constant.Value!)})",
            _ => Primitive(constant.Value!),
        };
    }

    // ---- Code for the assembly ----

    /// <summary>Turns an assembly name such as <c>Acme.Shared-Ui</c> into the identifier <c>AcmeSharedUi</c>.</summary>
    internal static string PublicRoutesName(string assemblyName)
    {
        var sb = new StringBuilder();
        var upper = true;
        foreach (var c in assemblyName)
        {
            if (!char.IsLetterOrDigit(c) && c != '_') { upper = true; continue; }
            sb.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = false;
        }

        if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, '_');
        return sb.ToString();
    }

    private static void EmitMap(SourceProductionContext spc, ImmutableArray<RouteModel> all, bool emitEndpoints, string? exposeAssembly)
    {
        if (all.IsDefaultOrEmpty) return;
        var ordered = all.OrderBy(r => r.HintName, StringComparer.Ordinal).ToArray();

        foreach (var group in ordered.Where(r => r.Key is not null).GroupBy(r => r.Key!, StringComparer.Ordinal))
        {
            var first = group.First();
            foreach (var other in group.Skip(1))
                spc.ReportDiagnostic(Diagnostic.Create(DuplicateRoute, other.Location?.ToLocation(), other.TypeName, first.TypeName));
        }

        if (!emitEndpoints) return;

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using global::Microsoft.AspNetCore.Builder;");
        sb.AppendLine();
        sb.AppendLine("namespace Hyper.Generated;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>The endpoints of the route records in this assembly.</summary>");
        sb.AppendLine("internal static class GeneratedRoutes");
        sb.AppendLine("{");
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Maps the route records in this assembly that a <c>Handle</c> method serves and that declare this group, or the");
        sb.AppendLine("    /// routes with no group when <paramref name=\"group\"/> is null. Templates are full paths, so the builder must have no prefix.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    public static global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder MapRoutes(this global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string? group = null)");
        sb.AppendLine("    {");
        var mapped = ordered.Where(r => r.Map is not null).GroupBy(r => r.Group, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
        if (mapped.Length > 0)
        {
            sb.AppendLine("        switch (group)");
            sb.AppendLine("        {");
            foreach (var routes in mapped)
            {
                sb.Append("            case ").Append(routes.Key is null ? "null" : Literal(routes.Key)).AppendLine(":");
                foreach (var route in routes)
                    sb.Append("                ").AppendLine(route.Map);
                sb.AppendLine("                break;");
            }

            sb.AppendLine("        }");
            sb.AppendLine();
        }

        sb.AppendLine("        return endpoints;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        if (exposeAssembly is not null)
        {
            // The name carries the assembly, so a host that references several libraries never sees two methods with one name.
            var name = PublicRoutesName(exposeAssembly);
            sb.AppendLine();
            sb.AppendLine("/// <summary>Lets a host map the routes of this assembly. Call <c>Map" + name + "Routes</c> on the host's builder.</summary>");
            sb.AppendLine("public static class " + name + "Routes");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>Maps the routes and lowered region endpoints of this assembly that declare <paramref name=\"group\"/>, or that have no group when it is null.</summary>");
            sb.AppendLine("    public static global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder Map" + name + "Routes(this global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string? group = null)");
            sb.AppendLine("        => GeneratedRoutes.MapRoutes(endpoints, group);");
            sb.AppendLine("}");
        }

        spc.AddSource("Hyper.GeneratedRoutes.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
    }
}
