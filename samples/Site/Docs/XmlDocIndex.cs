using System.Collections.Concurrent;
using System.Text;
using System.Xml.Linq;

namespace Site.Docs;

public sealed record XmlDocEntry(string? Summary, string? Remarks);

public sealed class XmlDocIndex
{
    private static readonly ConcurrentDictionary<string, XmlDocIndex> Cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, XElement> rawById;
    private readonly Dictionary<string, XmlDocEntry> typeDocs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<MethodDoc>> methodsByTypeAndName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XmlDocEntry> propsByTypeAndName = new(StringComparer.Ordinal);

    private sealed record MethodDoc(string[] ParamTypes, XmlDocEntry Entry);

    private XmlDocIndex(Dictionary<string, XElement> rawById)
    {
        this.rawById = rawById;

        foreach (var (id, el) in rawById)
        {
            if (id.Length < 3 || id[1] != ':') continue;
            var entry = ParseEntry(el, depth: 0);
            if (entry is null) continue;

            var kind = id[0];
            var rest = id[2..];

            switch (kind)
            {
                case 'T':
                    typeDocs[rest] = entry;
                    break;

                case 'P' or 'F':
                    var dot = rest.LastIndexOf('.');
                    if (dot > 0)
                        propsByTypeAndName[$"{rest[..dot]}|{rest[(dot + 1)..]}"] = entry;
                    break;

                case 'M':
                    var paren = rest.IndexOf('(');
                    var head = paren >= 0 ? rest[..paren] : rest;
                    var tick = head.IndexOf("``", StringComparison.Ordinal);
                    if (tick >= 0) head = head[..tick];
                    var mDot = head.LastIndexOf('.');
                    if (mDot <= 0) break;

                    var owner = head[..mDot];
                    var name = head[(mDot + 1)..];
                    var paramText = paren >= 0 && rest.EndsWith(')')
                        ? rest[(paren + 1)..^1]
                        : "";
                    var paramTypes = SplitTopLevel(paramText, ',')
                        .Select(NormalizeXmlType)
                        .ToArray();

                    if (name.StartsWith("get_", StringComparison.Ordinal) && paramTypes.Length == 0)
                    {
                        var propKey = $"{owner}|{name[4..]}";
                        propsByTypeAndName.TryAdd(propKey, entry);
                    }

                    var key = $"{owner}|{name}";
                    if (!methodsByTypeAndName.TryGetValue(key, out var list))
                    {
                        list = [];
                        methodsByTypeAndName[key] = list;
                    }
                    list.Add(new MethodDoc(paramTypes, entry));
                    break;
            }
        }
    }

    public int TypeCount => typeDocs.Count;
    public int MemberCount => propsByTypeAndName.Count + methodsByTypeAndName.Values.Sum(l => l.Count);

    public static XmlDocIndex ForSlug(string slug)
    {
        var key = slug == "hyper-ui-api" ? "Hyper.UI" : "Hyper";
        return Cache.GetOrAdd(key, Load);
    }

    private static XmlDocIndex Load(string assemblyName)
    {
        var resourceName = $"Site.XmlDocs.{assemblyName}.xml";
        using var stream = typeof(XmlDocIndex).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
            return new XmlDocIndex(new Dictionary<string, XElement>(StringComparer.Ordinal));

        var xdoc = XDocument.Load(stream);
        var map = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var member in xdoc.Descendants("member"))
        {
            var id = member.Attribute("name")?.Value;
            if (!string.IsNullOrEmpty(id))
                map[id] = member;
        }
        return new XmlDocIndex(map);
    }

    public XmlDocEntry? GetTypeDoc(string fullName)
    {
        var xmlType = ToXmlTypeName(fullName);
        return typeDocs.GetValueOrDefault(xmlType);
    }

    public XmlDocEntry? GetMemberDoc(string typeFullName, string memberName, string memberSignature, string kind)
    {
        var xmlOwner = ToXmlTypeName(typeFullName);

        if (kind is "Property" or "Enum value")
        {
            if (propsByTypeAndName.TryGetValue($"{xmlOwner}|{memberName}", out var propDoc))
                return propDoc;
        }

        if (kind is "Constructor" or "Method" or "Operator")
        {
            var lookupName = kind switch
            {
                "Constructor" => "#ctor",
                "Operator" => OperatorXmlName(memberSignature, memberName),
                _ => memberName,
            };

            if (methodsByTypeAndName.TryGetValue($"{xmlOwner}|{lookupName}", out var candidates))
            {
                var sigParams = ExtractSigParamTypes(memberSignature);
                foreach (var candidate in candidates)
                {
                    if (candidate.ParamTypes.Length == sigParams.Length
                        && candidate.ParamTypes.SequenceEqual(sigParams, StringComparer.Ordinal))
                        return candidate.Entry;
                }

                // Exact count fallback for single overload or extension receiver differences
                var countMatches = candidates.Where(c => c.ParamTypes.Length == sigParams.Length).ToArray();
                if (countMatches.Length == 1)
                    return countMatches[0].Entry;
            }
        }

        if (propsByTypeAndName.TryGetValue($"{xmlOwner}|{memberName}", out var fallbackProp))
            return fallbackProp;

        return null;
    }

    private XmlDocEntry? ParseEntry(XElement element, int depth)
    {
        var summary = FormatXmlNode(element.Element("summary"));
        var remarks = FormatXmlNode(element.Element("remarks"));

        if (summary is null && depth < 3)
        {
            var inherit = element.Element("inheritdoc")?.Attribute("cref")?.Value;
            if (!string.IsNullOrEmpty(inherit) && rawById.TryGetValue(inherit, out var target))
                return ParseEntry(target, depth + 1);
        }

        if (summary is null && remarks is null)
            return null;

        return new XmlDocEntry(summary, remarks);
    }

    private static string? FormatXmlNode(XElement? node)
    {
        if (node is null) return null;
        var sb = new StringBuilder();
        AppendNodeText(sb, node);
        var normalized = CollapseWhitespace(sb.ToString());
        return normalized.Length == 0 ? null : normalized;
    }

    private static void AppendNodeText(StringBuilder sb, XNode node)
    {
        if (node is XText txt)
        {
            sb.Append(txt.Value);
            return;
        }
        if (node is not XElement el) return;

        switch (el.Name.LocalName)
        {
            case "c":
                sb.Append('`').Append(CollapseWhitespace(el.Value)).Append('`');
                break;
            case "paramref" or "typeparamref":
                var name = el.Attribute("name")?.Value;
                if (!string.IsNullOrEmpty(name))
                    sb.Append('`').Append(name).Append('`');
                break;
            case "see" or "seealso":
                var inner = CollapseWhitespace(el.Value);
                if (!string.IsNullOrEmpty(inner))
                {
                    sb.Append('`').Append(inner).Append('`');
                    break;
                }
                var cref = el.Attribute("cref")?.Value ?? el.Attribute("href")?.Value;
                if (!string.IsNullOrEmpty(cref))
                    sb.Append('`').Append(FormatCref(cref)).Append('`');
                break;
            case "para":
                if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
                foreach (var child in el.Nodes()) AppendNodeText(sb, child);
                if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
                break;
            default:
                foreach (var child in el.Nodes()) AppendNodeText(sb, child);
                break;
        }
    }

    private static string FormatCref(string cref)
    {
        var s = cref.Length >= 2 && cref[1] == ':' ? cref[2..] : cref;
        var paren = s.IndexOf('(');
        if (paren >= 0) s = s[..paren];
        if (s.StartsWith("Hyper.UI.", StringComparison.Ordinal)) s = s["Hyper.UI.".Length..];
        else if (s.StartsWith("Hyper.", StringComparison.Ordinal)) s = s["Hyper.".Length..];
        else if (s.StartsWith("System.", StringComparison.Ordinal))
        {
            var lastDot = s.LastIndexOf('.');
            if (lastDot >= 0) s = s[(lastDot + 1)..];
        }
        s = s.Replace("``1", "<T>").Replace("`1", "<T>").Replace("#ctor", "constructor");
        return s;
    }

    private static string ToXmlTypeName(string fullName)
    {
        var ext = fullName.IndexOf(".extension(", StringComparison.Ordinal);
        if (ext >= 0) return fullName[..ext];

        var lt = fullName.IndexOf('<');
        if (lt < 0) return fullName;

        var gt = fullName.LastIndexOf('>');
        if (gt <= lt) return fullName;

        var args = SplitTopLevel(fullName[(lt + 1)..gt], ',');
        return $"{fullName[..lt]}`{Math.Max(1, args.Count)}";
    }

    private static string OperatorXmlName(string signature, string fallback) =>
        signature.Contains("implicit operator", StringComparison.Ordinal) ? "op_Implicit"
        : signature.Contains("explicit operator", StringComparison.Ordinal) ? "op_Explicit"
        : signature.Contains("operator +(", StringComparison.Ordinal) ? "op_Addition"
        : signature.Contains("operator ==(", StringComparison.Ordinal) ? "op_Equality"
        : signature.Contains("operator !=(", StringComparison.Ordinal) ? "op_Inequality"
        : fallback;

    private static string[] ExtractSigParamTypes(string signature)
    {
        var parenOpen = signature.IndexOf('(');
        var parenClose = signature.LastIndexOf(')');
        if (parenOpen < 0 || parenClose <= parenOpen) return [];

        var rawParams = SplitTopLevel(signature[(parenOpen + 1)..parenClose], ',');
        var list = new List<string>(rawParams.Count);
        foreach (var raw in rawParams)
        {
            var cleaned = StripParamModifiersAndDefault(raw);
            if (cleaned.Length == 0) continue;
            // Last whitespace-separated token is parameter name when not just a type
            var typePart = ExtractTypeBeforeParamName(cleaned);
            list.Add(NormalizeSigType(typePart));
        }
        return [.. list];
    }

    private static string StripParamModifiersAndDefault(string p)
    {
        var s = p.Trim();
        // Strip leading attributes like [ClientLambda]
        while (s.StartsWith('['))
        {
            var close = s.IndexOf(']');
            if (close < 0) break;
            s = s[(close + 1)..].TrimStart();
        }
        // Strip '= default' outside angle brackets / quotes
        var eq = FindTopLevelChar(s, '=');
        if (eq >= 0) s = s[..eq].TrimEnd();

        foreach (var prefix in new[] { "this ", "params ", "out ", "ref ", "in ", "scoped " })
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
                s = s[prefix.Length..].TrimStart();
        }
        return s;
    }

    private static string ExtractTypeBeforeParamName(string cleaned)
    {
        var depth = 0;
        var lastSpace = -1;
        for (var i = 0; i < cleaned.Length; i++)
        {
            var ch = cleaned[i];
            if (ch is '<' or '(' or '[') depth++;
            else if (ch is '>' or ')' or ']') depth--;
            else if (ch == ' ' && depth == 0) lastSpace = i;
        }
        return lastSpace > 0 ? cleaned[..lastSpace].Trim() : cleaned;
    }

    private static string NormalizeSigType(string t)
    {
        var s = t.Trim().TrimEnd('?');
        var lt = s.IndexOf('<');
        var suffix = "";
        if (s.EndsWith("[]", StringComparison.Ordinal))
        {
            suffix = "[]";
            s = s[..^2];
        }
        if (lt >= 0) s = s[..lt];

        s = AliasToClrSimple(s);
        var dot = s.LastIndexOf('.');
        if (dot >= 0) s = s[(dot + 1)..];
        if (s is "T" or "TEvent" or "TBuilder" or "TValue") s = "T";
        return s + suffix;
    }

    private static string NormalizeXmlType(string t)
    {
        var s = t.Trim();
        var suffix = "";
        if (s.EndsWith("[]", StringComparison.Ordinal))
        {
            suffix = "[]";
            s = s[..^2];
        }
        var brace = s.IndexOf('{');
        if (brace >= 0) s = s[..brace];
        var dot = s.LastIndexOf('.');
        if (dot >= 0) s = s[(dot + 1)..];
        var tick = s.IndexOf('`');
        if (tick >= 0) s = s[..tick];
        if (s.Length == 0 || s is "0" or "1") s = "T";
        return s + suffix;
    }

    private static string AliasToClrSimple(string type) => type switch
    {
        "string" => "String",
        "int" => "Int32",
        "long" => "Int64",
        "double" => "Double",
        "float" => "Single",
        "decimal" => "Decimal",
        "bool" => "Boolean",
        "object" => "Object",
        "byte" => "Byte",
        "char" => "Char",
        _ => type,
    };

    private static List<string> SplitTopLevel(string input, char separator)
    {
        var parts = new List<string>();
        if (string.IsNullOrWhiteSpace(input)) return parts;

        var depth = 0;
        var start = 0;
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c is '<' or '(' or '[' or '{') depth++;
            else if (c is '>' or ')' or ']' or '}') depth--;
            else if (c == separator && depth == 0)
            {
                parts.Add(input[start..i].Trim());
                start = i + 1;
            }
        }
        if (start < input.Length)
            parts.Add(input[start..].Trim());
        return parts;
    }

    private static int FindTopLevelChar(string input, char target)
    {
        var depth = 0;
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c is '<' or '(' or '[') depth++;
            else if (c is '>' or ')' or ']') depth--;
            else if (c == target && depth == 0) return i;
        }
        return -1;
    }

    private static string CollapseWhitespace(string text)
    {
        var sb = new StringBuilder(text.Length);
        var inSpace = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!inSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    inSpace = true;
                }
            }
            else
            {
                sb.Append(ch);
                inSpace = false;
            }
        }
        return sb.ToString().TrimEnd();
    }
}
