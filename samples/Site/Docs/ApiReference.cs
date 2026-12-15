using System.Collections.Concurrent;

namespace Site.Docs;

public sealed record ApiCategory(string Name, int Count);

public sealed record ApiMemberDoc(
    string Signature,
    string Kind,
    string Name,
    string? Summary,
    bool IsBoilerplate);

public sealed record ApiTypeDoc(
    string FullName,
    string ShortName,
    string AnchorId,
    string Category,
    string Declaration,
    string? Summary,
    string? Remarks,
    IReadOnlyList<ApiMemberDoc> MemberDocs,
    IReadOnlyList<string> Members,
    string? GuideSlug,
    string? GuideTitle)
{
    public IReadOnlyList<ApiMemberDoc> PrimaryMembers { get; } =
        [.. MemberDocs.Where(m => !m.IsBoilerplate)];

    public IReadOnlyList<ApiMemberDoc> BoilerplateMembers { get; } =
        [.. MemberDocs.Where(m => m.IsBoilerplate)];

    public string Code => Members.Count == 0
        ? Declaration
        : Declaration + "\n    " + string.Join("\n    ", Members);

    public bool Matches(string? query, string? category)
    {
        if (!string.IsNullOrEmpty(category) && !string.Equals(Category, category, StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.IsNullOrWhiteSpace(query))
            return true;

        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var term in terms)
        {
            var matched = FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || Category.Contains(term, StringComparison.OrdinalIgnoreCase)
                || Declaration.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (Summary?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (Remarks?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || MemberDocs.Any(m =>
                    m.Signature.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (m.Summary?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            if (!matched) return false;
        }
        return true;
    }

    public ApiMemberDoc? FirstMatchingMember(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return PrimaryMembers.FirstOrDefault(m => terms.All(t =>
                m.Signature.Contains(t, StringComparison.OrdinalIgnoreCase)
                || (m.Summary?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false)))
            ?? MemberDocs.FirstOrDefault(m => terms.Any(t =>
                m.Signature.Contains(t, StringComparison.OrdinalIgnoreCase)
                || (m.Summary?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false)));
    }
}

public sealed record ApiAssemblyDoc(
    string Slug,
    string AssemblyName,
    string Intro,
    int TotalMembers,
    IReadOnlyList<ApiCategory> Categories,
    IReadOnlyList<ApiTypeDoc> Types,
    IReadOnlyList<DocBlock> TrailingBlocks)
{
    public IReadOnlyList<ApiTypeDoc> Filter(string? query, string? category)
    {
        if (string.IsNullOrWhiteSpace(query) && string.IsNullOrWhiteSpace(category))
            return Types;
        return [.. Types.Where(t => t.Matches(query, category))];
    }
}

public static class ApiReference
{
    private static readonly ConcurrentDictionary<string, ApiAssemblyDoc> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ApiAssemblyDoc? Load(string slug)
    {
        if (DocCatalog.Load(slug) is not { } doc) return null;
        return Cache.GetOrAdd(slug, _ => Build(slug, doc));
    }

    private static ApiAssemblyDoc Build(string slug, DocDocument doc)
    {
        var intro = doc.Blocks.OfType<ParagraphBlock>().FirstOrDefault() is { } introPara
            ? string.Concat(introPara.Parts.Select(p => p switch
            {
                PlainInline x => x.Text,
                BoldInline x => x.Text,
                BoldCodeInline x => x.Text,
                ItalicInline x => x.Text,
                CodeInline x => x.Text,
                LinkInline x => x.Label,
                _ => "",
            }))
            : doc.Entry.Summary;

        var xml = XmlDocIndex.ForSlug(slug);
        var types = new List<ApiTypeDoc>();
        var trailing = new List<DocBlock>();
        var blocks = doc.Blocks;
        var inTrailing = false;

        for (var i = 0; i < blocks.Count; i++)
        {
            if (inTrailing)
            {
                trailing.Add(blocks[i]);
                continue;
            }

            if (blocks[i] is HeadingBlock { Level: 2 } h)
            {
                if (string.Equals(h.Text, "Type index", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (i + 1 < blocks.Count && blocks[i + 1] is CodeFenceBlock fence)
                {
                    types.Add(ParseType(slug, h, fence, xml));
                    i++;
                }
                else
                {
                    inTrailing = true;
                    trailing.Add(h);
                }
            }
        }

        var categoryOrder = slug == "hyper-ui-api"
            ? new[] { "Kit widgets", "Tokens and theme", "Data and public sites", "Other types" }
            : new[]
            {
                "Widgets and layout",
                "Modifiers and events",
                "Patches and streams",
                "Routes and regions",
                "Client code and DOM",
                "Theming and units",
                "Hosting and security",
                "Templates and rendering",
                "Other types",
            };

        var counts = types.GroupBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var categories = categoryOrder
            .Where(counts.ContainsKey)
            .Select(name => new ApiCategory(name, counts[name]))
            .ToArray();

        return new ApiAssemblyDoc(
            slug,
            slug == "hyper-ui-api" ? "Hyper.UI.dll" : "Hyper.dll",
            intro,
            types.Sum(t => t.Members.Count),
            categories,
            types,
            trailing);
    }

    private static ApiTypeDoc ParseType(string slug, HeadingBlock heading, CodeFenceBlock fence, XmlDocIndex xml)
    {
        var lines = fence.Code.ReplaceLineEndings("\n").Split('\n');
        var declLines = new List<string>();
        var memberLines = new List<string>();
        foreach (var line in lines)
        {
            if (line.StartsWith("    ", StringComparison.Ordinal))
                memberLines.Add(line[4..]);
            else if (line.Length > 0)
                declLines.Add(line);
        }

        var declaration = string.Join('\n', declLines);
        var isEnum = declaration.StartsWith("public enum ", StringComparison.Ordinal);
        var shortName = StripNamespace(heading.Text);
        var bareShort = shortName.Split('<')[0];
        var typeDoc = xml.GetTypeDoc(heading.Text);

        var memberDocs = new List<ApiMemberDoc>(memberLines.Count);
        foreach (var sig in memberLines)
        {
            var (kind, name) = ClassifyMember(sig, bareShort, isEnum);
            var boilerplate = IsBoilerplate(sig, name, declaration);
            var memberDoc = xml.GetMemberDoc(heading.Text, name, sig, kind);
            memberDocs.Add(new ApiMemberDoc(sig, kind, name, memberDoc?.Summary, boilerplate));
        }

        var (category, guideSlug, guideTitle) = Classify(slug, shortName);
        return new ApiTypeDoc(
            heading.Text,
            shortName,
            heading.Id,
            category,
            declaration,
            typeDoc?.Summary,
            typeDoc?.Remarks,
            memberDocs,
            memberLines,
            guideSlug,
            guideTitle);
    }

    private static (string Kind, string Name) ClassifyMember(string sig, string typeBareName, bool isEnum)
    {
        if (isEnum && sig.Contains(" = ", StringComparison.Ordinal))
            return ("Enum value", sig.Split(" = ")[0].Trim());

        if (sig.Contains(" operator ", StringComparison.Ordinal))
        {
            var opIdx = sig.IndexOf("operator ", StringComparison.Ordinal);
            var paren = sig.IndexOf('(', opIdx);
            var opName = paren > opIdx ? sig[opIdx..paren].Trim() : "operator";
            return ("Operator", opName);
        }

        var parenPos = sig.IndexOf('(');
        if (parenPos > 0)
        {
            var prefix = sig[..parenPos].Trim();
            var lt = prefix.IndexOf('<');
            var cleanPrefix = lt >= 0 ? prefix[..lt] : prefix;
            var space = cleanPrefix.LastIndexOf(' ');
            var methodName = space >= 0 ? cleanPrefix[(space + 1)..] : cleanPrefix;
            if (string.Equals(methodName, typeBareName, StringComparison.Ordinal))
                return ("Constructor", methodName);
            return ("Method", methodName);
        }

        var propEnd = sig.IndexOf(" {", StringComparison.Ordinal);
        if (propEnd > 0)
        {
            var beforeBrace = sig[..propEnd].Trim();
            var space = beforeBrace.LastIndexOf(' ');
            return ("Property", space >= 0 ? beforeBrace[(space + 1)..] : beforeBrace);
        }

        return ("Property", sig);
    }

    private static bool IsBoilerplate(string sig, string memberName, string declaration)
    {
        if (memberName is "<Clone>$" or "EqualityContract" or "Deconstruct" or "PrintMembers")
            return true;

        if (sig.Contains(" operator ==(", StringComparison.Ordinal) || sig.Contains(" operator !=(", StringComparison.Ordinal))
            return true;

        if (declaration.Contains(" record ", StringComparison.Ordinal))
        {
            if (memberName is "Equals" or "GetHashCode" or "ToString")
                return true;
            if (sig.StartsWith("protected ", StringComparison.Ordinal) && sig.Contains(" original)", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static string StripNamespace(string fullName)
    {
        if (fullName.StartsWith("Hyper.UI.", StringComparison.Ordinal)) return fullName["Hyper.UI.".Length..];
        if (fullName.StartsWith("Hyper.", StringComparison.Ordinal)) return fullName["Hyper.".Length..];
        return fullName;
    }

    private static (string Category, string? GuideSlug, string? GuideTitle) Classify(string slug, string name)
    {
        var bare = name.Split('<')[0];
        if (slug == "hyper-ui-api")
        {
            return bare switch
            {
                "Colors" or "Drafting" or "TextRoles" or "TextStyles" or "TextStyles.extension(Hyper.TextStyle)" or "Tokens"
                    => ("Tokens and theme", "theming", "Theming"),
                "ColumnWidth" or "DataColumn" or "SiteHeroLayout" or "SiteLink"
                    => ("Data and public sites", "kit", "The kit"),
                "ButtonVariant" or "Density" or "HyperUIOptions" or "Kit" or "MenuItem" or "Status"
                    => ("Kit widgets", "kit", "The kit"),
                _ => ("Other types", "kit", "The kit"),
            };
        }

        return bare switch
        {
            "Alignment" or "Axis" or "BorderSide" or "Breakpoint" or "ChoiceOption" or "Component"
                or "CrossAxisAlignment" or "EdgeInsets" or "FetchPriority" or "FlexFit" or "HeadingLevel"
                or "ImageLoading" or "ImageSource" or "InputType" or "LayoutBuilder" or "LayoutContext"
                or "LayoutException" or "LinkNavigation" or "MainAxisAlignment" or "MainAxisSize"
                or "Page" or "PageMetadata" or "ParentKind" or "PictureSource" or "SemanticTag"
                or "StackFit" or "SvgNode" or "TextDecoration" or "TextSpan" or "UploadedFile"
                or "Widget" or "Widgets"
                => ("Widgets and layout", "layout", "Layout"),

            "Command" or "DialogClosedBy" or "EventModifiers" or "EventName" or "Events"
                or "PopoverMode" or "WidgetModifiers"
                => ("Modifiers and events", "client-code", "Browser code"),

            "Patch" or "PatchOp" or "PatchOpKind" or "PatchStreamStats" or "StreamRequest"
                => ("Patches and streams", "patches-and-streams", "Patches and streams"),

            "CommandAttribute" or "IRoute" or "LoadAttribute" or "Region" or "RegionAttribute"
                or "RegionLoad" or "RouteAttribute"
                => ("Routes and regions", "regions", "Regions"),

            "Browser" or "ClientCode" or "ClientLambdaAttribute" or "ClientPlugins" or "ClientSignals"
                or "Css" or "CssStyle" or "DatastarActionAttribute" or "DatastarAttributeAttribute"
                or "DomElement" or "DomEvent" or "DomObject" or "DomStringMap" or "Expr"
                or "KeyboardEvent" or "MouseEvent" or "PointerEvent" or "Signal"
                or "SignalNameAttribute" or "Signals" or "WheelEvent"
                => ("Client code and DOM", "client-code", "Browser code"),

            "Brightness" or "Color" or "ColorToken" or "CoreTokens" or "FontToken" or "FontWeight"
                or "ImageToken" or "KeywordToken" or "Length" or "LengthToken" or "Radius" or "Space"
                or "TextRole" or "TextStyle" or "TextValue" or "ThemeData" or "ThemeMode" or "Token"
                => ("Theming and units", "theming", "Theming"),

            "CsrfExtensions" or "CsrfMode" or "HyperEndpointExtensions" or "HyperHostingExtensions"
                or "HyperOptions" or "HyperServiceExtensions" or "IScriptNonceFeature"
                or "ScriptNonce" or "SkipCsrfAttribute"
                => ("Hosting and security", "hosting", "Hosting"),

            "El" or "ITemplated" or "RenderContext" or "RenderRequest" or "TemplateMarkers" or "TemplateValues"
                => ("Templates and rendering", "templates", "Compiled templates"),

            _ => ("Other types", "hyper-api", "Hyper API"),
        };
    }
}
