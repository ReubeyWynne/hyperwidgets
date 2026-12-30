using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Text;

namespace Hyper;

/// <summary>
/// Implemented by the source generator for every <c>partial</c> component whose <c>Build</c> is a single expression.
/// The generator splits the expression into three kinds of parts:
/// <list type="bullet">
/// <item>Static parts, which don't depend on the component's data and are rendered once per template.</item>
/// <item>Holes: strings and child widgets that depend on the data. They are filled in on every render.</item>
/// <item>Structure values: any other data, such as a boolean that adds a class. Each combination gets its own template.</item>
/// </list>
/// </summary>
public interface ITemplated
{
    /// <summary>Evaluates the structure values and the holes for this instance.</summary>
    void Evaluate(TemplateValues values);

    /// <summary>Builds the tree with markers in place of the holes. Structure values use the real data.</summary>
    Widget BuildMarked(TemplateMarkers markers);
}

internal enum HoleKind : byte { None, String, Widget, List }

/// <summary>The structure values and holes of one component instance during one render.</summary>
public sealed class TemplateValues
{
    private static readonly object BoxedTrue = true, BoxedFalse = false;

    internal readonly List<object?> Keys = new(4);
    internal object?[] Holes = new object?[8];
    internal HoleKind[] Kinds = new HoleKind[8];
    internal int Count;
    private (bool Width, bool Height)[] holeExpands = new (bool, bool)[8];
    private bool[] holeExpandsComputed = new bool[8];
    private bool expandsReady;

    /// <summary>Clears the values so that the next render on this thread can reuse the object.</summary>
    internal void Reset()
    {
        Keys.Clear();
        Array.Clear(Holes, 0, Count);
        Array.Clear(holeExpandsComputed, 0, Count);
        Count = 0;
        expandsReady = false;
    }

    public void Key(bool value) => Keys.Add(value ? BoxedTrue : BoxedFalse);

    public void Key<T>(T value) => Keys.Add(value);

    public void Str(int index, string? value) => Set(index, HoleKind.String, value);

    public void Widget(int index, Widget? value) => Set(index, HoleKind.Widget, value);

    public void List(int index, IEnumerable<Widget?>? value) => Set(index, HoleKind.List, value);

    private void Set(int index, HoleKind kind, object? value)
    {
        if (index >= Holes.Length)
        {
            var newLength = Math.Max(index + 1, Holes.Length * 2);
            Array.Resize(ref Holes, newLength);
            Array.Resize(ref Kinds, newLength);
            Array.Resize(ref holeExpands, newLength);
            Array.Resize(ref holeExpandsComputed, newLength);
        }
        Holes[index] = value;
        Kinds[index] = kind;
        Count = Math.Max(Count, index + 1);
    }

    /// <summary>Whether one hole expands, computed on demand and cached for the current render.</summary>
    internal (bool Width, bool Height) ExpandOfHole(int index, RenderContext ctx)
    {
        if (holeExpandsComputed[index]) return holeExpands[index];
        var result = (false, false);
        switch (Kinds[index])
        {
            case HoleKind.Widget when Holes[index] is Widget w:
                result = w.ExpandsCached(ctx);
                break;
            case HoleKind.List when Holes[index] is IEnumerable<Widget?> seq:
                var list = seq as IReadOnlyList<Widget?>;
                if (list is null)
                {
                    list = seq.ToArray();
                    Holes[index] = list;
                }
                bool width = false, height = false;
                for (var j = 0; j < list.Count; j++)
                {
                    if (list[j] is not { } item) continue;
                    var e = item.ExpandsCached(ctx);
                    width |= e.Width;
                    height |= e.Height;
                }
                result = (width, height);
                break;
        }
        holeExpands[index] = result;
        holeExpandsComputed[index] = true;
        return result;
    }

    /// <summary>Whether each child widget hole expands. A parent's CSS can depend on it, so it is part of the template key.</summary>
    internal (bool Width, bool Height)[] ExpandsOfHoles(RenderContext ctx)
    {
        if (expandsReady) return holeExpands;
        for (var i = 0; i < Count; i++)
            ExpandOfHole(i, ctx);
        expandsReady = true;
        return holeExpands;
    }
}

/// <summary>Produces the markers that stand in for holes while a template records.</summary>
public sealed class TemplateMarkers
{
    private readonly TemplateValues values;
    private readonly RenderContext ctx;
    private readonly bool[] expandsRead;

    internal TemplateMarkers(TemplateValues values, RenderContext ctx, bool[] expandsRead)
    {
        this.values = values;
        this.ctx = ctx;
        this.expandsRead = expandsRead;
    }

    public string? Str(int index) => values.Holes[index] is null ? null : Markers.ForString(index);

    public Widget? Widget(int index) => values.Holes[index] is null ? null : new HoleWidget(index, values, ctx, expandsRead);

    // A list hole is recorded even when the list is empty, so that the same template serves any number of items.
    public IReadOnlyList<Widget?> List(int index) =>
        values.Holes[index] is IEnumerable<Widget?> ? [new HoleWidget(index, values, ctx, expandsRead)] : [];
}

/// <summary>Stands in for a child widget while a template records. It writes a marker and remembers its context.</summary>
internal sealed record HoleWidget(int Index, TemplateValues Values, RenderContext OwnerCtx, bool[] ExpandsRead) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx)
    {
        ExpandsRead[Index] = true;
        return Values.ExpandOfHole(Index, OwnerCtx);
    }

    protected internal override void RenderCore(RenderContext ctx) => Record(ctx);

    internal void Record(RenderContext ctx, Nodes.Attributes? wrapper = null)
    {
        if (ctx.Palette is not null)
            throw new TemplateNotSupportedException("A dynamic widget owns the palette root.");
        var recording = ctx.Shared.Recording
            ?? throw new InvalidOperationException("A template hole rendered outside a template recording.");
        RecordedDecorations? decorations = null;
        if (wrapper is not null)
        {
            // These values bypass the HTML parser, so a string marker here cannot be substituted at replay.
            if (wrapper.Attrs.Any(a => HasMarker(a.Name) || HasMarker(a.Value)) || wrapper.Classes.Any(HasMarker))
                throw new TemplateNotSupportedException("A widget hole wrapper requires live attribute values.");
            decorations = new RecordedDecorations(wrapper.Attrs, wrapper.Classes);
        }
        var path = ctx.Shared.SnapshotPathWidgets(excludeLast: wrapper is null ? 1 : 0);
        recording.WidgetHoles.Add(new RecordedHole(Index, ctx.Layout, ctx.Root, path, decorations));
        ctx.Out.Append(Markers.WidgetStart).Append((char)(Markers.IndexBase + Index)).Append(Markers.WidgetEnd);
    }

    private static bool HasMarker(string? text) => text?.Contains(Markers.StringStart) == true;
}

internal sealed record RecordedHole(int Index, LayoutContext Layout, RootAttrs Root, Widget[]? PathWidgets, RecordedDecorations? Decorations);

internal sealed record RecordedDecorations(ImmutableList<(string Name, string? Value)> Attrs, ImmutableList<string> Classes);

/// <summary>What a recording render collects besides its output.</summary>
internal sealed class Recording
{
    public HashSet<ThemeData> Themes { get; } = [];
    public List<RecordedHole> WidgetHoles { get; } = [];
    public List<string> Ids { get; } = [];
}

internal sealed class TemplateNotSupportedException(string reason) : Exception(reason);

/// <summary>
/// The marker format. Private-use characters can't come from the library's own output, so a marker survives
/// rendering unchanged. A string marker carries a probe: one sample of every character class, separated by
/// another private-use character. However the library escapes the probe, the result shows how it escapes each character.
/// </summary>
internal static class Markers
{
    public const char StringStart = '';
    public const char StringEnd = '';
    public const char ProbeSeparator = '';
    public const char WidgetStart = '';
    public const char WidgetEnd = '';
    public const char IndexBase = '';
    public const int RootIdIndex = 255;

    public static readonly string[] ProbeElements = BuildProbe();
    private static readonly string Probe = string.Join(ProbeSeparator, ProbeElements);
    private static readonly string[] StringMarkers = Enumerable.Range(0, 256)
        .Select(i => $"{StringStart}{(char)(IndexBase + i)}{Probe}{StringEnd}").ToArray();

    public static string ForString(int index) =>
        index < StringMarkers.Length ? StringMarkers[index] : throw new TemplateNotSupportedException("Too many holes.");

    private static string[] BuildProbe()
    {
        var elements = new List<string>();
        // Every ASCII character, control characters included, so that a mapping knows how each one is escaped.
        for (var c = 0x00; c <= 0x7F; c++) elements.Add(((char)c).ToString());
        elements.AddRange(["é", "€", " ", "中", "😀"]);
        return elements.ToArray();
    }
}

/// <summary>How a hole's text was escaped on its way into the output, learned from the probe.</summary>
internal sealed class Mapping
{
    public static readonly Mapping Identity = new(null);

    private readonly byte[]?[]? asciiUtf8;
    private readonly SearchValues<char>? mapped;

    private Mapping(string?[]? ascii)
    {
        if (ascii is not null)
        {
            asciiUtf8 = new byte[]?[128];
            for (var i = 0; i < 128; i++)
                if (ascii[i] is { } s) asciiUtf8[i] = Encoding.UTF8.GetBytes(s);
            mapped = SearchValues.Create(Enumerable.Range(0, 128).Where(i => ascii[i] is not null).Select(i => (char)i).ToArray());
        }
    }

    /// <summary>Reads the transformed probe. Returns null if the transformation isn't character by character.</summary>
    public static Mapping? From(string transformed)
    {
        var pieces = transformed.Split(Markers.ProbeSeparator);
        var elements = Markers.ProbeElements;
        if (pieces.Length != elements.Length) return null;

        string?[]? ascii = null;
        for (var i = 0; i < elements.Length; i++)
        {
            if (pieces[i] == elements[i]) continue;
            var e = elements[i];
            // Only ASCII is learned. Any other change, such as encoding non-ASCII text, isn't supported.
            if (e.Length != 1 || e[0] > 127) return null;
            ascii ??= new string?[128];
            ascii[e[0]] = pieces[i];
        }
        return ascii is null ? Identity : new Mapping(ascii);
    }

    public void Append(HtmlBuffer o, string value)
    {
        if (mapped is null)
        {
            o.Append(value);
            return;
        }

        var span = value.AsSpan();
        while (true)
        {
            var i = span.IndexOfAny(mapped);
            if (i < 0)
            {
                o.Append(span);
                return;
            }
            o.Append(span[..i]).AppendUtf8(asciiUtf8![span[i]]);
            span = span[(i + 1)..];
        }
    }
}

internal enum SegmentKind : byte { Literal, String, Widget }

/// <summary>One part of a template. A literal holds its text as UTF-8 bytes, encoded once when the template is recorded.</summary>
internal sealed record Segment(SegmentKind Kind, byte[]? Utf8, int Index, Mapping? Map, RecordedHole? Hole);

internal sealed class Template(Segment[] segments, HashSet<string> staticIds, int[] idHoles, ThemeData[] themes)
{
    public ThemeData[] Themes { get; } = themes;
    public Segment[] Segments { get; } = segments;

    /// <summary>
    /// Checks the data that fills an element id. The recording used marker text there, which <see cref="Key"/> lets
    /// through, so each render checks the real value and a bad key fails the same way as outside a template.
    /// </summary>
    public void CheckIds(TemplateValues values)
    {
        if (idHoles.Length == 0) return;
        foreach (var hole in idHoles)
            if (values.Holes[hole] is string s) Key.Validate(s);
    }

    /// <summary>Whether a partial render (Patch.PageElements) needs an element inside this template, which only a full render can capture.</summary>
    public bool CapturesInside(RenderShared shared, TemplateValues values)
    {
        foreach (var id in staticIds)
            if (shared.ShouldCapture(id)) return true;
        foreach (var hole in idHoles)
            if (values.Holes[hole] is string s && shared.ShouldCapture(s)) return true;
        return false;
    }
}

/// <summary>Identifies a template: the component's structure values, and everything about its position that affects CSS.</summary>
internal sealed class TemplateKey
{
    private readonly object?[] keys;
    private readonly byte[] holes;
    private readonly int[] expandsHoles;
    private readonly LayoutContext layout;
    private readonly RootAttrs root;
    private readonly bool hasRootId;
    private readonly string? palette;

    public TemplateKey(TemplateValues values, RenderContext ctx, bool[] expandsRead, LayoutContext layout, RootAttrs root, bool hasRootId)
    {
        keys = values.Keys.ToArray();
        holes = new byte[values.Count];
        var readCount = 0;
        for (var i = 0; i < holes.Length; i++)
        {
            var shape = values.Holes[i] is null ? Null : (byte)0;
            if (i < expandsRead.Length && expandsRead[i])
            {
                readCount++;
                var e = values.ExpandOfHole(i, ctx);
                if (e.Width) shape |= ExpandsWidth;
                if (e.Height) shape |= ExpandsHeight;
            }
            holes[i] = shape;
        }
        if (readCount == 0)
        {
            expandsHoles = [];
        }
        else
        {
            expandsHoles = new int[readCount];
            var at = 0;
            for (var i = 0; i < holes.Length; i++)
                if (i < expandsRead.Length && expandsRead[i]) expandsHoles[at++] = i;
        }
        this.layout = layout;
        this.root = root;
        this.hasRootId = hasRootId;
        palette = ctx.Palette?.Name;
    }

    // One byte for each hole, so that every hole counts, up to the generator's limit of 255.
    private const byte Null = 1, ExpandsWidth = 2, ExpandsHeight = 4;

    /// <summary>Compares against a component's current values without allocating anything.</summary>
    public bool Matches(TemplateValues values, RenderContext ctx, LayoutContext layout, RootAttrs root, bool hasRootId)
    {
        if (hasRootId != this.hasRootId || keys.Length != values.Keys.Count || holes.Length != values.Count) return false;
        for (var i = 0; i < keys.Length; i++)
            if (!Equals(keys[i], values.Keys[i])) return false;
        for (var i = 0; i < holes.Length; i++)
            if ((values.Holes[i] is null) != ((holes[i] & Null) != 0)) return false;
        if (!ReferenceEquals(layout, this.layout) && !layout.Equals(this.layout)) return false;
        if (palette != ctx.Palette?.Name || !SameRoot(root, this.root)) return false;
        for (var i = 0; i < expandsHoles.Length; i++)
        {
            var idx = expandsHoles[i];
            var e = values.ExpandOfHole(idx, ctx);
            var actual = (byte)((e.Width ? ExpandsWidth : 0) | (e.Height ? ExpandsHeight : 0));
            if (actual != (holes[idx] & (ExpandsWidth | ExpandsHeight))) return false;
        }
        return true;
    }

    private static bool SameRoot(RootAttrs a, RootAttrs b)
    {
        if (ReferenceEquals(a.Styles, b.Styles) && ReferenceEquals(a.Attrs, b.Attrs) && ReferenceEquals(a.Classes, b.Classes)) return true;
        if (a.Styles.Count != b.Styles.Count || a.Attrs.Count != b.Attrs.Count || a.Classes.Count != b.Classes.Count) return false;
        for (var i = 0; i < a.Classes.Count; i++)
            if (a.Classes[i] != b.Classes[i]) return false;
        for (var i = 0; i < a.Styles.Count; i++)
            if (a.Styles[i] != b.Styles[i]) return false;
        for (var i = 0; i < a.Attrs.Count; i++)
            if (a.Attrs[i] != b.Attrs[i]) return false;
        return true;
    }
}

/// <summary>
/// The templates of one component type. A type usually has a handful, so a linear scan without allocation is
/// faster than hashing. The array is replaced, never changed, so readers need no lock.
/// </summary>
internal sealed class TypeTemplates
{
    private (TemplateKey Key, Template? Template)[] entries = [];
    private (TemplateKey Key, (bool, bool) Expands)[] expands = [];
    private readonly Lock gate = new();

    public bool TryFind(TemplateValues values, RenderContext ctx, LayoutContext layout, RootAttrs root, bool hasRootId, out Template? template)
    {
        foreach (var (key, t) in entries)
        {
            if (key.Matches(values, ctx, layout, root, hasRootId))
            {
                template = t;
                return true;
            }
        }
        template = null;
        return false;
    }

    public void Add(TemplateKey key, Template? template)
    {
        lock (gate) entries = [.. entries, (key, template)];
    }

    public bool TryFindExpands(TemplateValues values, RenderContext ctx, out (bool, bool) result)
    {
        foreach (var (key, e) in expands)
        {
            if (key.Matches(values, ctx, LayoutContext.Viewport, RootAttrs.Empty, false))
            {
                result = e;
                return true;
            }
        }
        result = default;
        return false;
    }

    public void AddExpands(TemplateKey key, (bool, bool) result)
    {
        lock (gate) expands = [.. expands, (key, result)];
    }

    public int Count => entries.Length;

    /// <summary>How many of the recorded templates can render, as opposed to combinations that render normally.</summary>
    public int Usable => entries.Count(e => e.Template is not null);

    public int ExpandsCount => expands.Length;
}

/// <summary>Records templates, caches them and writes them.</summary>
internal static class TemplateEngine
{
    private static readonly ConcurrentDictionary<Type, TypeTemplates> Cache = new();

    public static int CachedTemplates => Cache.Values.Sum(t => t.Count);

    internal static TypeTemplates For(Type type) =>
        Cache.TryGetValue(type, out var t) ? t : Cache.GetOrAdd(type, static _ => new TypeTemplates());

    public static (bool Width, bool Height) Expands(Component component, ITemplated templated, RenderContext ctx)
    {
        var values = ctx.Shared.Values(component, templated);
        var cache = ctx.Shared.TemplatesFor(component.TemplateType);
        if (cache.TryFindExpands(values, ctx, out var result)) return result;

        // Expansion doesn't depend on the layout context, so this key uses a fixed one.
        var expandsRead = new bool[values.Count];
        var marked = templated.BuildMarked(new TemplateMarkers(values, ctx, expandsRead));
        result = marked.Expands(ctx);
        if (cache.ExpandsCount < ctx.Request.Options.MaxTemplatesPerComponent)
            cache.AddExpands(new TemplateKey(values, ctx, expandsRead, LayoutContext.Viewport, RootAttrs.Empty, false), result);
        return result;
    }

    /// <summary>Renders the component from its template. Returns false when the normal renderer must handle it.</summary>
    public static bool TryRender(Component component, ITemplated templated, RenderContext ctx)
    {
        var componentKey = component.Key;
        var ctxRootId = ctx.Root.Id;
        if (componentKey is not null && ctxRootId is not null && componentKey.Value != ctxRootId)
            return false; // The normal renderer reports the conflict.
        var rootId = componentKey?.Value ?? ctxRootId;

        var rented = !ctx.Shared.TryGetValues(component, out var values);
        if (rented)
        {
            values = ctx.Shared.RentValues();
            templated.Evaluate(values);
        }
        try
        {
            var cache = ctx.Shared.TemplatesFor(component.TemplateType);
            if (!cache.TryFind(values, ctx, ctx.Layout, ctx.Root, rootId is not null, out var template))
            {
                // A component whose structure values keep changing would add templates without limit, and every lookup
                // scans them. After the limit, new combinations render normally.
                if (cache.Count >= ctx.Request.Options.MaxTemplatesPerComponent) return false;
                var expandsRead = new bool[values.Count];
                template = Record(templated, values, expandsRead, ctx, rootId is not null);
                cache.Add(new TemplateKey(values, ctx, expandsRead, ctx.Layout, ctx.Root, rootId is not null), template);
            }
            if (template is null) return false;
            foreach (var theme in template.Themes)
            {
                Nodes.Theme.RequireRegistered(theme, ctx);
                ctx.Shared.Recording?.Themes.Add(theme);
            }
            template.CheckIds(values);
            if (ctx.Shared.HasCapture && template.CapturesInside(ctx.Shared, values)) return false;

            // Verification renders the normal way before and after the template. Data can change in between
            // (a live job's status, say), so a mismatch only counts when both normal renders agree.
            var before = ctx.Request.Options.VerifyTemplates ? RenderNormally(component, ctx) : null;

            // Recording confirmed that one literal element owns the incoming palette.
            ctx.Palette?.Claim(ctx);
            var o = ctx.Out;
            var start = o.Length;
            foreach (var segment in template.Segments)
            {
                switch (segment.Kind)
                {
                    case SegmentKind.Literal:
                        o.AppendUtf8(segment.Utf8);
                        break;
                    case SegmentKind.String:
                        var text = segment.Index == Markers.RootIdIndex ? rootId! : (string)values.Holes[segment.Index]!;
                        segment.Map!.Append(o, text);
                        break;
                    case SegmentKind.Widget:
                        var hole = segment.Hole!;
                        var childCtx = ctx.Palette is null && ReferenceEquals(hole.Layout, ctx.Layout) && ReferenceEquals(hole.Root, ctx.Root)
                            ? ctx
                            : ctx with { Layout = hole.Layout, Root = hole.Root, Palette = null };
                        var pathWidgets = hole.PathWidgets;
                        if (pathWidgets is not null) ctx.Shared.PushPath(pathWidgets);
                        try
                        {
                            var holeValue = values.Holes[hole.Index];
                            if (holeValue is Widget widget)
                            {
                                if (hole.Decorations is { } decorations)
                                {
                                    if (widget is Nodes.Attributes attributes)
                                        widget = attributes with
                                        {
                                            Attrs = attributes.Attrs.AddRange(decorations.Attrs),
                                            Classes = attributes.Classes.AddRange(decorations.Classes),
                                        };
                                    else
                                        childCtx = childCtx.WithRootAttrs(decorations.Attrs, decorations.Classes);
                                }
                                widget.Render(childCtx);
                            }
                            else if (holeValue is IReadOnlyList<Widget?> list)
                                for (var i = 0; i < list.Count; i++) list[i]?.Render(childCtx);
                            else if (holeValue is IEnumerable<Widget?> seq)
                                foreach (var item in seq) item?.Render(childCtx);
                        }
                        finally
                        {
                            if (pathWidgets is not null) ctx.Shared.PopPath(pathWidgets.Length);
                        }
                        break;
                }
            }

            if (rootId is not null && ctx.Shared.ShouldCapture(rootId))
                ctx.Shared.AddCaptured(rootId, start);

            if (before is not null)
                Verify(component, ctx, before, o.ToString(start, o.Length - start));
            return true;
        }
        finally
        {
            if (rented) ctx.Shared.ReturnValues(values);
        }
    }

    private static Template? Record(ITemplated templated, TemplateValues values, bool[] expandsRead, RenderContext ctx, bool hasRootId)
    {
        try
        {
            var marked = templated.BuildMarked(new TemplateMarkers(values, ctx, expandsRead));
            var shared = new RenderShared { Recording = new Recording() };
            var root = hasRootId ? ctx.Root with { Id = Markers.ForString(Markers.RootIdIndex) } : ctx.Root;
            var palette = FreshPalette(ctx);
            string output;
            try
            {
                marked.Render(ctx with { Shared = shared, Root = root, Palette = palette });
                if (palette is { Claimed: false }) return null;
                output = shared.Out.ToString();
            }
            finally
            {
                shared.ReleaseCaches();
                shared.Out.Dispose();
            }
            return Parse(output, shared.Recording, values, hasRootId);
        }
        catch (TemplateNotSupportedException)
        {
            return null;
        }
    }

    private static Template? Parse(string text, Recording recording, TemplateValues values, bool hasRootId)
    {
        var segments = new List<Segment>();
        var literal = new StringBuilder();
        var stringUses = new int[Math.Max(values.Count, 1)];
        var widgetUses = new int[Math.Max(values.Count, 1)];
        var rootIdUses = 0;

        void Flush()
        {
            if (literal.Length == 0) return;
            segments.Add(new Segment(SegmentKind.Literal, Encoding.UTF8.GetBytes(literal.ToString()), 0, null, null));
            literal.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case Markers.StringStart:
                {
                    var index = text[i + 1] - Markers.IndexBase;
                    var end = text.IndexOf(Markers.StringEnd, i + 2);
                    if (end < 0) return null;
                    var map = Mapping.From(text[(i + 2)..end]);
                    if (map is null) return null;
                    Flush();
                    segments.Add(new Segment(SegmentKind.String, null, index, map, null));
                    if (index == Markers.RootIdIndex) rootIdUses++;
                    else stringUses[index]++;
                    i = end;
                    break;
                }
                case Markers.WidgetStart:
                {
                    var index = text[i + 1] - Markers.IndexBase;
                    if (i + 2 >= text.Length || text[i + 2] != Markers.WidgetEnd) return null;
                    var hole = recording.WidgetHoles.Find(h => h.Index == index);
                    if (hole is null) return null;
                    Flush();
                    segments.Add(new Segment(SegmentKind.Widget, null, index, null, hole));
                    widgetUses[index]++;
                    i += 2;
                    break;
                }
                case Markers.StringEnd or Markers.ProbeSeparator or Markers.WidgetEnd:
                    return null; // A marker was split or rearranged.
                default:
                    literal.Append(c);
                    break;
            }
        }
        Flush();

        // Every hole must reach the output exactly as recorded. A string that vanished may have been changed in a way
        // that the probe can't detect, so the component falls back to normal rendering.
        for (var i = 0; i < values.Count; i++)
        {
            if (values.Holes[i] is null) continue;
            switch (values.Kinds[i])
            {
                case HoleKind.String when stringUses[i] == 0:
                case HoleKind.Widget when widgetUses[i] != 1:
                case HoleKind.List when widgetUses[i] != 1:
                    return null;
            }
        }
        if (hasRootId && rootIdUses == 0) return null;

        var staticIds = new HashSet<string>();
        var idHoles = new List<int>();
        foreach (var id in recording.Ids)
        {
            var at = id.IndexOf(Markers.StringStart);
            if (at < 0) staticIds.Add(id);
            else if (id.Length > at + 1 && id[at + 1] - Markers.IndexBase is var index && index != Markers.RootIdIndex)
                idHoles.Add(index);
        }

        return new Template(segments.ToArray(), staticIds, idHoles.ToArray(), recording.Themes.ToArray());
    }

    private static PaletteRoot? FreshPalette(RenderContext ctx) =>
        ctx.Palette is { } palette ? new PaletteRoot(palette.Name) : null;

    private static string RenderNormally(Component component, RenderContext ctx)
    {
        var shared = new RenderShared();
        try
        {
            component.RenderWithoutTemplate(ctx with { Shared = shared, Palette = FreshPalette(ctx) });
            return shared.Out.ToString();
        }
        finally
        {
            shared.ReleaseCaches();
            shared.Out.Dispose();
        }
    }

    private static void Verify(Component component, RenderContext ctx, string before, string actual)
    {
        if (actual == before) return;
        var after = RenderNormally(component, ctx);
        if (actual == after || after != before) return; // The data changed while rendering.

        var at = 0;
        while (at < before.Length && at < actual.Length && before[at] == actual[at]) at++;
        throw new InvalidOperationException(
            $"The compiled template for {component.TemplateType.Name} differs from normal rendering at character {at}.\n" +
            $"Expected: …{Excerpt(before, at)}…\nActual:   …{Excerpt(actual, at)}…");
    }

    private static string Excerpt(string s, int at) => s.Substring(Math.Max(0, at - 60), Math.Min(120, s.Length - Math.Max(0, at - 60)));
}
