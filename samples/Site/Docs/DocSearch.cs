namespace Site.Docs;

public sealed record SearchHit(
    string Title,
    string Href,
    string Section,
    string Snippet,
    string Scope,
    int Score);

public static class DocSearch
{
    private sealed record IndexEntry(
        string Title,
        string Href,
        string Section,
        string Snippet,
        string Scope,
        string SearchText,
        string PlainBody,
        ApiTypeDoc? ApiType,
        int BasePriority,
        string? MemberName = null);

    private static readonly Lazy<IReadOnlyList<IndexEntry>> Entries = new(BuildIndex);

    public static IReadOnlyList<SearchHit> Search(string? query, string? scope = null, int limit = 24)
    {
        var list = Entries.Value;
        var normScope = NormalizeScope(scope);

        if (string.IsNullOrWhiteSpace(query))
        {
            return
            [
                .. list
                    .Where(e => MatchesScope(e.Scope, normScope) && e.BasePriority >= 2)
                    .Take(limit)
                    .Select(e => new SearchHit(e.Title, e.Href, e.Section, e.Snippet, e.Scope, e.BasePriority)),
            ];
        }

        var trimmed = query.Trim();
        var terms = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var candidates = new List<(IndexEntry Entry, int Score)>();

        foreach (var entry in list)
        {
            if (!MatchesScope(entry.Scope, normScope)) continue;

            var allMatch = true;
            foreach (var term in terms)
            {
                if (entry.MemberName is not null)
                {
                    // A member hit matches on its own name and summary only. Matching the type's name
                    // would list every member of a type whenever someone searches for the type.
                    if (!entry.SearchText.Contains(term, StringComparison.OrdinalIgnoreCase))
                    {
                        allMatch = false;
                        break;
                    }
                    continue;
                }

                if (!entry.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                    && !entry.Section.Contains(term, StringComparison.OrdinalIgnoreCase)
                    && !entry.SearchText.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    allMatch = false;
                    break;
                }
            }
            if (!allMatch) continue;

            if (entry.MemberName is { } memberName)
            {
                var memberScore = 0;
                if (string.Equals(memberName, trimmed, StringComparison.OrdinalIgnoreCase)) memberScore += 100;
                else if (memberName.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase)) memberScore += 60;
                else if (memberName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)) memberScore += 30;
                foreach (var term in terms)
                    if (memberName.Contains(term, StringComparison.OrdinalIgnoreCase)) memberScore += 10;
                candidates.Add((entry, memberScore));
                continue;
            }

            var score = entry.BasePriority * 10;
            if (string.Equals(entry.Title, trimmed, StringComparison.OrdinalIgnoreCase)) score += 200;
            else if (entry.Title.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase)) score += 120;
            else if (entry.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase)) score += 80;
            if (entry.Section.Contains(trimmed, StringComparison.OrdinalIgnoreCase)) score += 45;

            foreach (var term in terms)
            {
                if (entry.Title.Contains(term, StringComparison.OrdinalIgnoreCase)) score += 30;
                if (entry.Snippet.Contains(term, StringComparison.OrdinalIgnoreCase)) score += 10;
                if (entry.PlainBody.Contains(term, StringComparison.OrdinalIgnoreCase)) score += 8;
            }

            if (entry.ApiType is { } api)
            {
                foreach (var term in terms)
                {
                    if (api.Summary?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) score += 24;
                    if (api.Remarks?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) score += 12;
                    if (api.PrimaryMembers.Any(m => m.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || m.Signature.Contains(term, StringComparison.OrdinalIgnoreCase))) score += 28;
                    if (api.PrimaryMembers.Any(m => m.Summary?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)) score += 16;
                }
            }

            candidates.Add((entry, score));
        }

        return
        [
            .. candidates
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.Entry.Title, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(c =>
                {
                    var entry = c.Entry;
                    var snippet = entry.MemberName is not null ? entry.Snippet : BuildContextualSnippet(entry, terms, trimmed);
                    return new SearchHit(entry.Title, entry.Href, entry.Section, snippet, entry.Scope, c.Score);
                }),
        ];
    }

    public static string NormalizeScope(string? scope) => scope?.ToLowerInvariant() switch
    {
        "guides" => "Guides",
        "api" => "API",
        "diagnostics" => "Diagnostics",
        "playground" => "Playground",
        _ => "All",
    };

    private static bool MatchesScope(string entryScope, string filterScope) =>
        filterScope == "All" || string.Equals(entryScope, filterScope, StringComparison.OrdinalIgnoreCase);

    private static string BuildContextualSnippet(IndexEntry entry, string[] terms, string trimmed)
    {
        if (entry.ApiType is { } api)
        {
            if (api.FirstMatchingMember(trimmed) is { } matchedMember)
            {
                if (string.IsNullOrEmpty(matchedMember.Summary))
                    return ExtractWindow(matchedMember.Signature, terms, 165);

                var cleanSummary = CleanDocSnippet(matchedMember.Summary);
                var combined = $"{matchedMember.Signature}: {cleanSummary}";
                if (combined.Length <= 165) return combined;
                if (matchedMember.Signature.Length < 110)
                {
                    var rem = 165 - matchedMember.Signature.Length - 2;
                    return $"{matchedMember.Signature}: {ExtractWindow(cleanSummary, terms, rem)}";
                }
                return ExtractWindow(combined, terms, 165);
            }

            if (!string.IsNullOrWhiteSpace(api.Summary))
            {
                var cleanSummary = CleanDocSnippet(api.Summary);
                if (terms.Any(t => cleanSummary.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    return ExtractWindow(cleanSummary, terms, 165);
            }

            if (!string.IsNullOrWhiteSpace(api.Remarks))
            {
                var cleanRemarks = CleanDocSnippet(api.Remarks);
                if (terms.Any(t => cleanRemarks.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    return ExtractWindow(cleanRemarks, terms, 165);
            }
        }

        if (!string.IsNullOrEmpty(entry.PlainBody)
            && !terms.Any(t => entry.Snippet.Contains(t, StringComparison.OrdinalIgnoreCase))
            && terms.Any(t => entry.PlainBody.Contains(t, StringComparison.OrdinalIgnoreCase)))
        {
            return ExtractWindow(entry.PlainBody, terms, 165);
        }

        return entry.Snippet;
    }

    private static string ExtractWindow(string source, string[] terms, int max)
    {
        if (string.IsNullOrEmpty(source) || max <= 20) return Truncate(source, Math.Max(20, max));
        var clean = CollapseWhitespace(source);
        if (clean.Length <= max) return clean;

        var hitIndex = -1;
        foreach (var term in terms)
        {
            var idx = clean.IndexOf(term, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0 && (hitIndex < 0 || idx < hitIndex)) hitIndex = idx;
        }

        if (hitIndex < 0 || hitIndex < max / 2)
            return Truncate(clean, max);

        var start = Math.Max(0, hitIndex - max / 3);
        while (start > 0 && !char.IsWhiteSpace(clean[start - 1])) start++;
        if (start >= hitIndex) start = Math.Max(0, hitIndex - 16);

        var end = Math.Min(clean.Length, start + max - 2);
        var slice = clean[start..end].Trim();
        var prefix = start > 0 ? "…" : "";
        var suffix = end < clean.Length ? "…" : "";
        return prefix + slice + suffix;
    }

    private static IReadOnlyList<IndexEntry> BuildIndex()
    {
        var items = new List<IndexEntry>
        {
            new("Overview", "/", "Playground", "Interactive workbench, task-based links and guide directory.", "Playground",
                "overview workbench team invite dialog form validation live search region scoped theme browser lambdas html", "", null, 3),
            new("Showcase", "/showcase", "Playground", "Sample apps built with hyperwidgets: Skirmish multiplayer war game, Fieldwork Studio portfolio and feature demos.", "Playground",
                "showcase skirmish portfolio fieldwork gallery demos multiplayer apps", "", null, 3),
            new("Clockwork House", "/clockwork", "Playground", "Full-viewport SVG cutaway house with pneumatic mail tubes, tape deck sequencer, boiler whistle, cat, blackout switch and star notes.", "Playground",
                "clockwork house flash cutaway svg pneumatic tube boiler cat telescope sequencer web audio stars", "", null, 3),
            new("Kit gallery", "/kit", "Playground", "Hyper.UI buttons, density, typography, overlays, public-site helpers and DataList.", "Playground",
                "kit gallery buttons density popover menu dialog sheet datalist sitehero sitegallery theme", "", null, 3),
            new("Layout lab", "/layout", "Playground", "Interactive Flutter-style flex, Split, AutoGrid, Wrap, Stack, RawTable and LayoutException tester.", "Playground",
                "layout lab flex row column expanded split autogrid wrap scroll stack positioned svg rawtable richtext layoutexception", "", null, 3),
            new("Forms and validation", "/forms", "Playground", "Typed inputs, client constraint checks, UploadedFile uploads and server validation errors.", "Playground",
                "forms validation textfield inputfield filefield textarea select radiogroup checkbox submitbutton uploadedfile", "", null, 3),
            new("Streams and patches", "/streams", "Playground", "Deferred SSR streaming, HTTP/2 Patch.Stream jobs and sparse keyed list edits.", "Playground",
                "streams patches deferred sse http2 todo append remove viewtransition", "", null, 3),
            new("Benchmarks", "/benchmarks", "Playground", "Compiled UTF-8 template throughput, allocations, Native AOT and 900-stream fan-out metrics.", "Playground",
                "benchmarks throughput allocations skirmish portfolio native aot", "", null, 3),
        };

        foreach (var entry in DocCatalog.All)
        {
            if (entry.Slug is "hyper-api" or "hyper-ui-api")
                continue;

            var scope = entry.Slug == "diagnostics" ? "Diagnostics" : "Guides";
            items.Add(new IndexEntry(
                entry.Title,
                $"/docs/{entry.Slug}",
                scope,
                entry.Summary,
                scope,
                $"{entry.Title} {entry.Summary} {entry.Slug}",
                entry.Summary,
                null,
                entry.Slug is "getting-started" or "architecture" ? 3 : 2));

            if (DocCatalog.Load(entry.Slug) is { } doc)
            {
                foreach (var sec in DocMarkdown.ExtractSections(doc))
                {
                    if (sec.Level == 1 || string.IsNullOrEmpty(sec.Id)) continue;
                    var snippet = Truncate(sec.PlainText.Length > 0 ? sec.PlainText : entry.Summary, 165);
                    items.Add(new IndexEntry(
                        sec.Title,
                        $"/docs/{entry.Slug}#{sec.Id}",
                        entry.Title,
                        snippet,
                        scope,
                        $"{entry.Title} {sec.Title} {sec.PlainText}",
                        sec.PlainText,
                        null,
                        1));
                }
            }
        }

        foreach (var apiSlug in new[] { "hyper-api", "hyper-ui-api" })
        {
            if (ApiReference.Load(apiSlug) is not { } api) continue;
            var label = apiSlug == "hyper-ui-api" ? "Hyper.UI API" : "Hyper API";
            items.Add(new IndexEntry(
                label,
                $"/docs/{apiSlug}",
                "API",
                api.Intro,
                "API",
                $"{label} {api.Intro}",
                api.Intro,
                null,
                2));

            foreach (var type in api.Types)
            {
                var baseSnippet = !string.IsNullOrWhiteSpace(type.Summary)
                    ? CleanDocSnippet(type.Summary)
                    : type.PrimaryMembers.Count > 0
                        ? string.Join(" · ", type.PrimaryMembers.Take(3).Select(m => m.Signature))
                        : type.Declaration;
                var memberBlob = string.Join(' ', type.MemberDocs.Select(m =>
                    string.IsNullOrEmpty(m.Summary) ? m.Signature : $"{m.Signature} {m.Summary}"));

                items.Add(new IndexEntry(
                    type.FullName,
                    $"/docs/{apiSlug}#{type.AnchorId}",
                    $"{label} / {type.Category}",
                    Truncate(baseSnippet, 165),
                    "API",
                    $"{type.FullName} {type.ShortName} {type.Category} {type.Summary} {type.Remarks} {type.Declaration} {memberBlob}",
                    type.Summary is { Length: > 0 } sum ? CleanDocSnippet(sum) : "",
                    type,
                    0));

                var bareName = type.ShortName.Split('<')[0];
                foreach (var member in type.MemberDocs)
                {
                    if (member.IsBoilerplate) continue;
                    var title = member.Kind switch
                    {
                        "Constructor" => $"new {bareName}(…)",
                        "Operator" => $"{bareName} {member.Name}",
                        _ => $"{bareName}.{member.Name}",
                    };
                    var memberSnippet = string.IsNullOrWhiteSpace(member.Summary)
                        ? member.Signature
                        : $"{member.Signature}: {CleanDocSnippet(member.Summary)}";
                    items.Add(new IndexEntry(
                        title,
                        $"/docs/{apiSlug}?type={type.AnchorId}#{member.AnchorId}",
                        $"{label} / {type.FullName}",
                        Truncate(memberSnippet, 165),
                        "API",
                        $"{member.Name} {member.Summary}",
                        "",
                        null,
                        0,
                        member.Name));
                }
            }
        }

        return items;
    }

    private static string CleanDocSnippet(string value) => value.Replace("`", "");

    private static string CollapseWhitespace(string value) =>
        string.IsNullOrEmpty(value) ? "" : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Truncate(string value, int max)
    {
        var clean = CollapseWhitespace(value);
        return clean.Length <= max ? clean : clean[..(max - 1)].TrimEnd() + "…";
    }
}
