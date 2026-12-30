# Hyper.UI API baseline

Public and protected signatures in the Release build of `Hyper.UI.dll` for `net11.0`. Includes 59 types and 699 declared members, including compiler-generated record members. Inherited members appear under their declaring type.

## Type index

- [`Hyper.UI.ButtonVariant`](#hyper-ui-buttonvariant) (6)
- [`Hyper.UI.Choice<TId>`](#hyper-ui-choice-1) (13)
- [`Hyper.UI.ChoicePage<TId>`](#hyper-ui-choicepage-1) (11)
- [`Hyper.UI.ChoiceQuery`](#hyper-ui-choicequery) (12)
- [`Hyper.UI.Colors`](#hyper-ui-colors) (18)
- [`Hyper.UI.ColumnWidth`](#hyper-ui-columnwidth) (10)
- [`Hyper.UI.Crumb`](#hyper-ui-crumb) (12)
- [`Hyper.UI.DataColumn<T>`](#hyper-ui-datacolumn-1) (14)
- [`Hyper.UI.DateConstraints`](#hyper-ui-dateconstraints) (5)
- [`Hyper.UI.Density`](#hyper-ui-density) (4)
- [`Hyper.UI.Drafting`](#hyper-ui-drafting) (1)
- [`Hyper.UI.Field<TModel, TValue>`](#hyper-ui-field-2) (11)
- [`Hyper.UI.FieldPath`](#hyper-ui-fieldpath) (17)
- [`Hyper.UI.FormAttempt`](#hyper-ui-formattempt) (15)
- [`Hyper.UI.FormBindResult<TModel>`](#hyper-ui-formbindresult-1) (13)
- [`Hyper.UI.FormBinder`](#hyper-ui-formbinder) (6)
- [`Hyper.UI.FormConflict<TModel>`](#hyper-ui-formconflict-1) (11)
- [`Hyper.UI.FormDescriptor<TModel>`](#hyper-ui-formdescriptor-1) (5)
- [`Hyper.UI.FormError`](#hyper-ui-formerror) (11)
- [`Hyper.UI.FormErrors`](#hyper-ui-formerrors) (13)
- [`Hyper.UI.FormFieldReader`](#hyper-ui-formfieldreader) (11)
- [`Hyper.UI.FormModelAttribute`](#hyper-ui-formmodelattribute) (1)
- [`Hyper.UI.FormState`](#hyper-ui-formstate) (5)
- [`Hyper.UI.GridColumn<T, TColumn>`](#hyper-ui-gridcolumn-2) (14)
- [`Hyper.UI.GridFilter`](#hyper-ui-gridfilter) (12)
- [`Hyper.UI.GridFilterRange`](#hyper-ui-gridfilterrange) (4)
- [`Hyper.UI.GridLocal`](#hyper-ui-gridlocal) (1)
- [`Hyper.UI.GridPage`](#hyper-ui-gridpage) (12)
- [`Hyper.UI.GridPaging`](#hyper-ui-gridpaging) (15)
- [`Hyper.UI.GridPagingKind`](#hyper-ui-gridpagingkind) (4)
- [`Hyper.UI.GridQuery<TColumn>`](#hyper-ui-gridquery-1) (16)
- [`Hyper.UI.GridResult<T>`](#hyper-ui-gridresult-1) (11)
- [`Hyper.UI.GridSelection`](#hyper-ui-gridselection) (12)
- [`Hyper.UI.GridSort<TColumn>`](#hyper-ui-gridsort-1) (11)
- [`Hyper.UI.HyperUIOptions`](#hyper-ui-hyperuioptions) (6)
- [`Hyper.UI.IFormValidator<TModel>`](#hyper-ui-iformvalidator-1) (1)
- [`Hyper.UI.IconName`](#hyper-ui-iconname) (53)
- [`Hyper.UI.Kit`](#hyper-ui-kit) (88)
- [`Hyper.UI.KitStyles`](#hyper-ui-kitstyles) (5)
- [`Hyper.UI.LazyBatch`](#hyper-ui-lazybatch) (1)
- [`Hyper.UI.LazyBatch<T>`](#hyper-ui-lazybatch-1) (11)
- [`Hyper.UI.LazyColumn<T>`](#hyper-ui-lazycolumn-1) (17)
- [`Hyper.UI.MenuItem`](#hyper-ui-menuitem) (17)
- [`Hyper.UI.MotionStyles`](#hyper-ui-motionstyles) (10)
- [`Hyper.UI.PaletteCommand`](#hyper-ui-palettecommand) (22)
- [`Hyper.UI.RouteTab`](#hyper-ui-routetab) (13)
- [`Hyper.UI.SheetPlacement`](#hyper-ui-sheetplacement) (3)
- [`Hyper.UI.SiteHeroLayout`](#hyper-ui-siteherolayout) (3)
- [`Hyper.UI.SiteLink`](#hyper-ui-sitelink) (11)
- [`Hyper.UI.SortDirection`](#hyper-ui-sortdirection) (4)
- [`Hyper.UI.Status`](#hyper-ui-status) (5)
- [`Hyper.UI.SvgIcon`](#hyper-ui-svgicon) (4)
- [`Hyper.UI.TabPanel`](#hyper-ui-tabpanel) (12)
- [`Hyper.UI.TextRoles`](#hyper-ui-textroles) (5)
- [`Hyper.UI.TextStyles`](#hyper-ui-textstyles) (6)
- [`Hyper.UI.TextStyles.extension(Hyper.TextStyle)`](#hyper-ui-textstyles-extension(hyper-textstyle)) (6)
- [`Hyper.UI.Tokens`](#hyper-ui-tokens) (18)
- [`Hyper.UI.TreeNode`](#hyper-ui-treenode) (23)
- [`Hyper.UI.VirtualColumn<T>`](#hyper-ui-virtualcolumn-1) (18)

<a id="hyper-ui-buttonvariant"></a>

## Hyper.UI.ButtonVariant

```csharp
public enum Hyper.UI.ButtonVariant
    public ButtonVariant()
    Accent = 1
    Danger = 4
    Ghost = 3
    Outline = 2
    Primary = 0
```

<a id="hyper-ui-choice-1"></a>

## Hyper.UI.Choice<TId>

```csharp
public sealed record Hyper.UI.Choice<TId> : System.IEquatable<Hyper.UI.Choice<TId>> where TId : notnull
    public Choice(TId Id, string Label)
    public string? Description { get; init; }
    public bool Disabled { get; init; }
    public TId Id { get; init; }
    public string Label { get; init; }
    public Hyper.UI.Choice<TId> <Clone>$()
    public void Deconstruct(out TId Id, out string Label)
    public bool Equals(Hyper.UI.Choice<TId>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.Choice<TId>? left, Hyper.UI.Choice<TId>? right)
    public static bool operator !=(Hyper.UI.Choice<TId>? left, Hyper.UI.Choice<TId>? right)
```

<a id="hyper-ui-choicepage-1"></a>

## Hyper.UI.ChoicePage<TId>

```csharp
public sealed record Hyper.UI.ChoicePage<TId> : System.IEquatable<Hyper.UI.ChoicePage<TId>> where TId : notnull
    public ChoicePage(System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> Items, string? NextCursor = null)
    public System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> Items { get; init; }
    public string? NextCursor { get; init; }
    public Hyper.UI.ChoicePage<TId> <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> Items, out string? NextCursor)
    public bool Equals(Hyper.UI.ChoicePage<TId>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.ChoicePage<TId>? left, Hyper.UI.ChoicePage<TId>? right)
    public static bool operator !=(Hyper.UI.ChoicePage<TId>? left, Hyper.UI.ChoicePage<TId>? right)
```

<a id="hyper-ui-choicequery"></a>

## Hyper.UI.ChoiceQuery

```csharp
public sealed record Hyper.UI.ChoiceQuery : System.IEquatable<Hyper.UI.ChoiceQuery>
    public ChoiceQuery(string Text, int Limit = 20, string? Cursor = null)
    public string? Cursor { get; init; }
    public int Limit { get; init; }
    public string Text { get; init; }
    public Hyper.UI.ChoiceQuery <Clone>$()
    public void Deconstruct(out string Text, out int Limit, out string? Cursor)
    public bool Equals(Hyper.UI.ChoiceQuery? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.ChoiceQuery? left, Hyper.UI.ChoiceQuery? right)
    public static bool operator !=(Hyper.UI.ChoiceQuery? left, Hyper.UI.ChoiceQuery? right)
```

<a id="hyper-ui-colors"></a>

## Hyper.UI.Colors

```csharp
public static class Hyper.UI.Colors
    public static Hyper.ColorToken Accent { get; }
    public static Hyper.ColorToken AccentSoft { get; }
    public static Hyper.ColorToken Border { get; }
    public static Hyper.ColorToken BorderStrong { get; }
    public static Hyper.ColorToken Canvas { get; }
    public static Hyper.ColorToken Danger { get; }
    public static Hyper.ColorToken Focus { get; }
    public static Hyper.ColorToken Ink { get; }
    public static Hyper.ColorToken InkMuted { get; }
    public static Hyper.ColorToken InkSubtle { get; }
    public static Hyper.ColorToken OnAccent { get; }
    public static Hyper.ColorToken OnPrimary { get; }
    public static Hyper.ColorToken Primary { get; }
    public static Hyper.ColorToken Success { get; }
    public static Hyper.ColorToken Surface { get; }
    public static Hyper.ColorToken SurfaceRaised { get; }
    public static Hyper.ColorToken SurfaceSubtle { get; }
    public static Hyper.ColorToken Warning { get; }
```

<a id="hyper-ui-columnwidth"></a>

## Hyper.UI.ColumnWidth

```csharp
public readonly record struct Hyper.UI.ColumnWidth : System.IEquatable<Hyper.UI.ColumnWidth>
    public ColumnWidth()
    public static Hyper.UI.ColumnWidth Auto { get; }
    public bool Equals(Hyper.UI.ColumnWidth other)
    public override bool Equals(object obj)
    public static Hyper.UI.ColumnWidth Fixed(Hyper.Length width)
    public static Hyper.UI.ColumnWidth Flex(double share = 1)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.ColumnWidth left, Hyper.UI.ColumnWidth right)
    public static bool operator !=(Hyper.UI.ColumnWidth left, Hyper.UI.ColumnWidth right)
```

<a id="hyper-ui-crumb"></a>

## Hyper.UI.Crumb

```csharp
public sealed record Hyper.UI.Crumb : System.IEquatable<Hyper.UI.Crumb>
    public Crumb(string Label, string? Href = null)
    public string? Href { get; init; }
    public string Label { get; init; }
    public Hyper.UI.Crumb <Clone>$()
    public void Deconstruct(out string Label, out string? Href)
    public bool Equals(Hyper.UI.Crumb? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public static Hyper.UI.Crumb To(string label, Hyper.IRoute route)
    public override string ToString()
    public static bool operator ==(Hyper.UI.Crumb? left, Hyper.UI.Crumb? right)
    public static bool operator !=(Hyper.UI.Crumb? left, Hyper.UI.Crumb? right)
```

<a id="hyper-ui-datacolumn-1"></a>

## Hyper.UI.DataColumn<T>

```csharp
public sealed record Hyper.UI.DataColumn<T> : System.IEquatable<Hyper.UI.DataColumn<T>>
    public DataColumn(string Header, System.Func<T, Hyper.Widget> Cell)
    public bool AlignEnd { get; init; }
    public System.Func<T, Hyper.Widget> Cell { get; init; }
    public string Header { get; init; }
    public bool Sticky { get; init; }
    public Hyper.UI.ColumnWidth Width { get; init; }
    public Hyper.UI.DataColumn<T> <Clone>$()
    public void Deconstruct(out string Header, out System.Func<T, Hyper.Widget> Cell)
    public bool Equals(Hyper.UI.DataColumn<T>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.DataColumn<T>? left, Hyper.UI.DataColumn<T>? right)
    public static bool operator !=(Hyper.UI.DataColumn<T>? left, Hyper.UI.DataColumn<T>? right)
```

<a id="hyper-ui-dateconstraints"></a>

## Hyper.UI.DateConstraints

```csharp
public static class Hyper.UI.DateConstraints
    public static string FormatIso(System.DateOnly value)
    public static bool TryParseIso(string? value, out System.DateOnly date)
    public static bool TryParseOptionalIso(string? value, out System.DateOnly? date)
    public static string? Validate(System.DateOnly value, System.DateOnly? min = null, System.DateOnly? max = null, System.Globalization.CultureInfo? culture = null)
    public static string? ValidateRange(System.DateOnly? start, System.DateOnly? end, System.DateOnly? min = null, System.DateOnly? max = null, bool allowEqual = true, bool allowOpenStart = true, bool allowOpenEnd = true, System.Globalization.CultureInfo? culture = null)
```

<a id="hyper-ui-density"></a>

## Hyper.UI.Density

```csharp
public enum Hyper.UI.Density
    public Density()
    Comfortable = 2
    Compact = 0
    Default = 1
```

<a id="hyper-ui-drafting"></a>

## Hyper.UI.Drafting

```csharp
public static class Hyper.UI.Drafting
    public static Hyper.ThemeData Theme { get; }
```

<a id="hyper-ui-field-2"></a>

## Hyper.UI.Field<TModel, TValue>

```csharp
public sealed record Hyper.UI.Field<TModel, TValue> : System.IEquatable<Hyper.UI.Field<TModel, TValue>>
    public Field(Hyper.UI.FieldPath Path, System.Func<TModel, TValue> Read)
    public Hyper.UI.FieldPath Path { get; init; }
    public System.Func<TModel, TValue> Read { get; init; }
    public Hyper.UI.Field<TModel, TValue> <Clone>$()
    public void Deconstruct(out Hyper.UI.FieldPath Path, out System.Func<TModel, TValue> Read)
    public bool Equals(Hyper.UI.Field<TModel, TValue>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.Field<TModel, TValue>? left, Hyper.UI.Field<TModel, TValue>? right)
    public static bool operator !=(Hyper.UI.Field<TModel, TValue>? left, Hyper.UI.Field<TModel, TValue>? right)
```

<a id="hyper-ui-fieldpath"></a>

## Hyper.UI.FieldPath

```csharp
public readonly struct Hyper.UI.FieldPath : System.IEquatable<Hyper.UI.FieldPath>
    public FieldPath()
    public FieldPath(string Value)
    public string ElementId { get; }
    public string OrderFieldName { get; }
    public string PresenceMarkerName { get; }
    public string Value { get; init; }
    public Hyper.UI.FieldPath Child(string segment)
    public static string DecodeKey(string encoded)
    public void Deconstruct(out string Value)
    public static string EncodeKey(string key)
    public bool Equals(Hyper.UI.FieldPath other)
    public override bool Equals(object obj)
    public override int GetHashCode()
    public Hyper.UI.FieldPath Item(string key)
    public override string ToString()
    public static bool operator ==(Hyper.UI.FieldPath left, Hyper.UI.FieldPath right)
    public static bool operator !=(Hyper.UI.FieldPath left, Hyper.UI.FieldPath right)
```

<a id="hyper-ui-formattempt"></a>

## Hyper.UI.FormAttempt

```csharp
public sealed record Hyper.UI.FormAttempt : System.IEquatable<Hyper.UI.FormAttempt>
    public FormAttempt(System.Collections.Generic.IReadOnlyDictionary<Hyper.UI.FieldPath, System.Collections.Generic.IReadOnlyList<string>> Values)
    public static Hyper.UI.FormAttempt Empty { get; }
    public System.Collections.Generic.IReadOnlyDictionary<Hyper.UI.FieldPath, System.Collections.Generic.IReadOnlyList<string>> Values { get; init; }
    public Hyper.UI.FormAttempt <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyDictionary<Hyper.UI.FieldPath, System.Collections.Generic.IReadOnlyList<string>> Values)
    public string? DisplayValue(Hyper.UI.FieldPath path, string? fallback)
    public bool Equals(Hyper.UI.FormAttempt? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public bool TryGetMany(Hyper.UI.FieldPath path, out System.Collections.Generic.IReadOnlyList<string> values)
    public bool TryGetOrder(Hyper.UI.FieldPath collectionPath, out System.Collections.Generic.IReadOnlyList<string> keys)
    public bool TryGetScalar(Hyper.UI.FieldPath path, out string? value)
    public static bool operator ==(Hyper.UI.FormAttempt? left, Hyper.UI.FormAttempt? right)
    public static bool operator !=(Hyper.UI.FormAttempt? left, Hyper.UI.FormAttempt? right)
```

<a id="hyper-ui-formbindresult-1"></a>

## Hyper.UI.FormBindResult<TModel>

```csharp
public sealed record Hyper.UI.FormBindResult<TModel> : System.IEquatable<Hyper.UI.FormBindResult<TModel>>
    public FormBindResult(Hyper.UI.FormAttempt Attempt, TModel? Model, Hyper.UI.FormErrors Errors)
    public Hyper.UI.FormAttempt Attempt { get; init; }
    public Hyper.UI.FormErrors Errors { get; init; }
    public TModel? Model { get; init; }
    public bool Succeeded { get; }
    public Hyper.UI.FormBindResult<TModel> <Clone>$()
    public void Deconstruct(out Hyper.UI.FormAttempt Attempt, out TModel? Model, out Hyper.UI.FormErrors Errors)
    public bool Equals(Hyper.UI.FormBindResult<TModel>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.FormBindResult<TModel>? left, Hyper.UI.FormBindResult<TModel>? right)
    public static bool operator !=(Hyper.UI.FormBindResult<TModel>? left, Hyper.UI.FormBindResult<TModel>? right)
```

<a id="hyper-ui-formbinder"></a>

## Hyper.UI.FormBinder

```csharp
public static class Hyper.UI.FormBinder
    public const string VersionFieldName = "__version"
    public static Hyper.UI.FormBindResult<TModel> Bind<TModel>(Hyper.UI.FormDescriptor<TModel> descriptor, System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> form, System.Func<Hyper.UI.FormFieldReader, TModel> parse, Hyper.UI.IFormValidator<TModel>? validator = null)
    public static Hyper.UI.FormBindResult<TModel> Bind<TModel>(Hyper.UI.FormDescriptor<TModel> descriptor, System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, string>> form, System.Func<Hyper.UI.FormFieldReader, TModel> parse, Hyper.UI.IFormValidator<TModel>? validator = null)
    public static Hyper.UI.FormAttempt ReadAttempt<TModel>(Hyper.UI.FormDescriptor<TModel> descriptor, System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> form, out Hyper.UI.FormErrors errors)
    public static Hyper.UI.FormAttempt ReadAttempt<TModel>(Hyper.UI.FormDescriptor<TModel> descriptor, System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, string>> form, out Hyper.UI.FormErrors errors)
    public static string? ReadVersion(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> form)
```

<a id="hyper-ui-formconflict-1"></a>

## Hyper.UI.FormConflict<TModel>

```csharp
public sealed record Hyper.UI.FormConflict<TModel> : System.IEquatable<Hyper.UI.FormConflict<TModel>>
    public FormConflict(TModel Current, string Version)
    public TModel Current { get; init; }
    public string Version { get; init; }
    public Hyper.UI.FormConflict<TModel> <Clone>$()
    public void Deconstruct(out TModel Current, out string Version)
    public bool Equals(Hyper.UI.FormConflict<TModel>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.FormConflict<TModel>? left, Hyper.UI.FormConflict<TModel>? right)
    public static bool operator !=(Hyper.UI.FormConflict<TModel>? left, Hyper.UI.FormConflict<TModel>? right)
```

<a id="hyper-ui-formdescriptor-1"></a>

## Hyper.UI.FormDescriptor<TModel>

```csharp
public sealed class Hyper.UI.FormDescriptor<TModel>
    public FormDescriptor()
    public Hyper.UI.FormDescriptor<TModel> Collection<TItem>(Hyper.UI.Field<TModel, System.Collections.Generic.IReadOnlyList<TItem>> field, System.Func<TItem, string> itemKey, System.Action<Hyper.UI.FormDescriptor<TItem>> item)
    public Hyper.UI.FormDescriptor<TModel> Many<TId>(Hyper.UI.Field<TModel, System.Collections.Generic.IReadOnlyList<TId>> field) where TId : notnull
    public Hyper.UI.FormDescriptor<TModel> Number<TNumber>(Hyper.UI.Field<TModel, TNumber> field)
    public Hyper.UI.FormDescriptor<TModel> Text(Hyper.UI.Field<TModel, string?> field)
```

<a id="hyper-ui-formerror"></a>

## Hyper.UI.FormError

```csharp
public sealed record Hyper.UI.FormError : System.IEquatable<Hyper.UI.FormError>
    public FormError(System.Collections.Generic.IReadOnlyList<Hyper.UI.FieldPath> Paths, string Message)
    public string Message { get; init; }
    public System.Collections.Generic.IReadOnlyList<Hyper.UI.FieldPath> Paths { get; init; }
    public Hyper.UI.FormError <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyList<Hyper.UI.FieldPath> Paths, out string Message)
    public bool Equals(Hyper.UI.FormError? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.FormError? left, Hyper.UI.FormError? right)
    public static bool operator !=(Hyper.UI.FormError? left, Hyper.UI.FormError? right)
```

<a id="hyper-ui-formerrors"></a>

## Hyper.UI.FormErrors

```csharp
public sealed record Hyper.UI.FormErrors : System.IEquatable<Hyper.UI.FormErrors>
    public FormErrors(System.Collections.Generic.IReadOnlyList<Hyper.UI.FormError> Items)
    public static Hyper.UI.FormErrors Empty { get; }
    public bool IsEmpty { get; }
    public System.Collections.Generic.IReadOnlyList<Hyper.UI.FormError> Items { get; init; }
    public Hyper.UI.FormErrors <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyList<Hyper.UI.FormError> Items)
    public bool Equals(Hyper.UI.FormErrors? other)
    public override bool Equals(object? obj)
    public System.Collections.Generic.IReadOnlyList<string> ForPath(Hyper.UI.FieldPath path)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.FormErrors? left, Hyper.UI.FormErrors? right)
    public static bool operator !=(Hyper.UI.FormErrors? left, Hyper.UI.FormErrors? right)
```

<a id="hyper-ui-formfieldreader"></a>

## Hyper.UI.FormFieldReader

```csharp
public sealed class Hyper.UI.FormFieldReader
    public Hyper.UI.FieldPath Prefix { get; }
    public System.Collections.Generic.IReadOnlyList<TItem> Collection<TItem>(Hyper.UI.FieldPath collectionPath, System.Func<string, Hyper.UI.FormFieldReader, TItem> readItem)
    public decimal Decimal(Hyper.UI.FieldPath path, bool required = true)
    public double Double(Hyper.UI.FieldPath path, bool required = true)
    public int Int(Hyper.UI.FieldPath path, bool required = true)
    public long Long(Hyper.UI.FieldPath path, bool required = true)
    public System.Collections.Generic.IReadOnlyList<TId> Many<TId>(Hyper.UI.FieldPath path, System.Func<string, (bool Ok, TId Value)> parser) where TId : notnull
    public System.Collections.Generic.IReadOnlyList<string> ManyStrings(Hyper.UI.FieldPath path)
    public string? OptionalText(Hyper.UI.FieldPath path)
    public Hyper.UI.FieldPath Resolve(Hyper.UI.FieldPath relative)
    public string Text(Hyper.UI.FieldPath path, bool required = false)
```

<a id="hyper-ui-formmodelattribute"></a>

## Hyper.UI.FormModelAttribute

```csharp
[System.AttributeUsageAttribute(System.AttributeTargets.Class | System.AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class Hyper.UI.FormModelAttribute : System.Attribute
    public FormModelAttribute()
```

<a id="hyper-ui-formstate"></a>

## Hyper.UI.FormState

```csharp
public enum Hyper.UI.FormState
    public FormState()
    Clean = 0
    Conflict = 3
    Dirty = 1
    Pending = 2
```

<a id="hyper-ui-gridcolumn-2"></a>

## Hyper.UI.GridColumn<T, TColumn>

```csharp
public sealed record Hyper.UI.GridColumn<T, TColumn> : System.IEquatable<Hyper.UI.GridColumn<T, TColumn>> where TColumn : struct, System.Enum
    public GridColumn(TColumn Key, Hyper.UI.DataColumn<T> Column)
    public Hyper.UI.DataColumn<T> Column { get; init; }
    public System.Func<Hyper.UI.GridFilter, Hyper.Widget>? Filter { get; init; }
    public TColumn Key { get; init; }
    public System.Func<T, System.IComparable?>? Sort { get; init; }
    public bool Sortable { get; init; }
    public Hyper.UI.GridColumn<T, TColumn> <Clone>$()
    public void Deconstruct(out TColumn Key, out Hyper.UI.DataColumn<T> Column)
    public bool Equals(Hyper.UI.GridColumn<T, TColumn>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridColumn<T, TColumn>? left, Hyper.UI.GridColumn<T, TColumn>? right)
    public static bool operator !=(Hyper.UI.GridColumn<T, TColumn>? left, Hyper.UI.GridColumn<T, TColumn>? right)
```

<a id="hyper-ui-gridfilter"></a>

## Hyper.UI.GridFilter

```csharp
public sealed record Hyper.UI.GridFilter : System.IEquatable<Hyper.UI.GridFilter>
    public GridFilter(string Name, string? Attempt, System.Collections.Generic.IReadOnlyList<string> Errors)
    public string? Attempt { get; init; }
    public System.Collections.Generic.IReadOnlyList<string> Errors { get; init; }
    public string Name { get; init; }
    public Hyper.UI.GridFilter <Clone>$()
    public void Deconstruct(out string Name, out string? Attempt, out System.Collections.Generic.IReadOnlyList<string> Errors)
    public bool Equals(Hyper.UI.GridFilter? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridFilter? left, Hyper.UI.GridFilter? right)
    public static bool operator !=(Hyper.UI.GridFilter? left, Hyper.UI.GridFilter? right)
```

<a id="hyper-ui-gridfilterrange"></a>

## Hyper.UI.GridFilterRange

```csharp
public static class Hyper.UI.GridFilterRange
    public static string? Join(string? start, string? end)
    public static (string? Start, string? End) Split(string? attempt)
    public static bool TryParseDateRange(string? from, string? to, out System.DateOnly? start, out System.DateOnly? end, out System.Collections.Generic.IReadOnlyList<string> errors, System.DateOnly? min = null, System.DateOnly? max = null)
    public static bool TryParseNumericRange(string? minText, string? maxText, out decimal? min, out decimal? max, out System.Collections.Generic.IReadOnlyList<string> errors)
```

<a id="hyper-ui-gridlocal"></a>

## Hyper.UI.GridLocal

```csharp
public static class Hyper.UI.GridLocal
    public static Hyper.UI.GridResult<T> Apply<T, TColumn>(System.Collections.Generic.IEnumerable<T> source, Hyper.UI.GridQuery<TColumn> query, System.Collections.Generic.IReadOnlyList<Hyper.UI.GridColumn<T, TColumn>> columns, System.Func<T, TColumn, string, bool>? filter = null) where TColumn : struct, System.Enum
```

<a id="hyper-ui-gridpage"></a>

## Hyper.UI.GridPage

```csharp
public sealed record Hyper.UI.GridPage : System.IEquatable<Hyper.UI.GridPage>
    public GridPage(int Number = 1, int Size = 25, string? Cursor = null)
    public string? Cursor { get; init; }
    public int Number { get; init; }
    public int Size { get; init; }
    public Hyper.UI.GridPage <Clone>$()
    public void Deconstruct(out int Number, out int Size, out string? Cursor)
    public bool Equals(Hyper.UI.GridPage? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridPage? left, Hyper.UI.GridPage? right)
    public static bool operator !=(Hyper.UI.GridPage? left, Hyper.UI.GridPage? right)
```

<a id="hyper-ui-gridpaging"></a>

## Hyper.UI.GridPaging

```csharp
public sealed record Hyper.UI.GridPaging : System.IEquatable<Hyper.UI.GridPaging>
    public bool HasNext { get; }
    public Hyper.UI.GridPagingKind Kind { get; }
    public string? NextCursor { get; }
    public string? PreviousCursor { get; }
    public int? TotalCount { get; }
    public Hyper.UI.GridPaging <Clone>$()
    public static Hyper.UI.GridPaging Cursor(string? next, string? previous)
    public bool Equals(Hyper.UI.GridPaging? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static Hyper.UI.GridPaging Total(int count)
    public static Hyper.UI.GridPaging Unknown(bool hasNext)
    public static bool operator ==(Hyper.UI.GridPaging? left, Hyper.UI.GridPaging? right)
    public static bool operator !=(Hyper.UI.GridPaging? left, Hyper.UI.GridPaging? right)
```

<a id="hyper-ui-gridpagingkind"></a>

## Hyper.UI.GridPagingKind

```csharp
public enum Hyper.UI.GridPagingKind
    public GridPagingKind()
    Cursor = 2
    Total = 0
    Unknown = 1
```

<a id="hyper-ui-gridquery-1"></a>

## Hyper.UI.GridQuery<TColumn>

```csharp
public sealed record Hyper.UI.GridQuery<TColumn> : System.IEquatable<Hyper.UI.GridQuery<TColumn>> where TColumn : struct, System.Enum
    public GridQuery()
    public System.Collections.Generic.IReadOnlyDictionary<TColumn, string> Filters { get; init; }
    public Hyper.UI.GridPage Page { get; init; }
    public Hyper.UI.GridSort<TColumn>? Sort { get; init; }
    public Hyper.UI.GridQuery<TColumn> <Clone>$()
    public bool Equals(Hyper.UI.GridQuery<TColumn>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public Hyper.UI.GridQuery<TColumn> WithCursor(string? cursor)
    public Hyper.UI.GridQuery<TColumn> WithFilter(TColumn column, string? value)
    public Hyper.UI.GridQuery<TColumn> WithPage(int number)
    public Hyper.UI.GridQuery<TColumn> WithPageSize(int size)
    public Hyper.UI.GridQuery<TColumn> WithSort(TColumn column)
    public static bool operator ==(Hyper.UI.GridQuery<TColumn>? left, Hyper.UI.GridQuery<TColumn>? right)
    public static bool operator !=(Hyper.UI.GridQuery<TColumn>? left, Hyper.UI.GridQuery<TColumn>? right)
```

<a id="hyper-ui-gridresult-1"></a>

## Hyper.UI.GridResult<T>

```csharp
public sealed record Hyper.UI.GridResult<T> : System.IEquatable<Hyper.UI.GridResult<T>>
    public GridResult(System.Collections.Generic.IReadOnlyList<T> Rows, Hyper.UI.GridPaging Paging)
    public Hyper.UI.GridPaging Paging { get; init; }
    public System.Collections.Generic.IReadOnlyList<T> Rows { get; init; }
    public Hyper.UI.GridResult<T> <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyList<T> Rows, out Hyper.UI.GridPaging Paging)
    public bool Equals(Hyper.UI.GridResult<T>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridResult<T>? left, Hyper.UI.GridResult<T>? right)
    public static bool operator !=(Hyper.UI.GridResult<T>? left, Hyper.UI.GridResult<T>? right)
```

<a id="hyper-ui-gridselection"></a>

## Hyper.UI.GridSelection

```csharp
public sealed record Hyper.UI.GridSelection : System.IEquatable<Hyper.UI.GridSelection>
    public GridSelection(System.Collections.Generic.IReadOnlySet<string> Keys, string FieldName, Hyper.Widget Actions)
    public Hyper.Widget Actions { get; init; }
    public string FieldName { get; init; }
    public System.Collections.Generic.IReadOnlySet<string> Keys { get; init; }
    public Hyper.UI.GridSelection <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlySet<string> Keys, out string FieldName, out Hyper.Widget Actions)
    public bool Equals(Hyper.UI.GridSelection? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridSelection? left, Hyper.UI.GridSelection? right)
    public static bool operator !=(Hyper.UI.GridSelection? left, Hyper.UI.GridSelection? right)
```

<a id="hyper-ui-gridsort-1"></a>

## Hyper.UI.GridSort<TColumn>

```csharp
public sealed record Hyper.UI.GridSort<TColumn> : System.IEquatable<Hyper.UI.GridSort<TColumn>> where TColumn : struct, System.Enum
    public GridSort(TColumn Column, Hyper.UI.SortDirection Direction)
    public TColumn Column { get; init; }
    public Hyper.UI.SortDirection Direction { get; init; }
    public Hyper.UI.GridSort<TColumn> <Clone>$()
    public void Deconstruct(out TColumn Column, out Hyper.UI.SortDirection Direction)
    public bool Equals(Hyper.UI.GridSort<TColumn>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.GridSort<TColumn>? left, Hyper.UI.GridSort<TColumn>? right)
    public static bool operator !=(Hyper.UI.GridSort<TColumn>? left, Hyper.UI.GridSort<TColumn>? right)
```

<a id="hyper-ui-hyperuioptions"></a>

## Hyper.UI.HyperUIOptions

```csharp
public static class Hyper.UI.HyperUIOptions
    public static Hyper.HyperOptions UseCombobox(this Hyper.HyperOptions options)
    public static Hyper.HyperOptions UseCommandPalette(this Hyper.HyperOptions options)
    public static Hyper.HyperOptions UseHyperUI(this Hyper.HyperOptions options, Hyper.ThemeData? theme = null)
    public static Hyper.HyperOptions UseToasts(this Hyper.HyperOptions options)
    public static Hyper.HyperOptions UseTree(this Hyper.HyperOptions options)
    public static Hyper.HyperOptions UseVirtualColumns(this Hyper.HyperOptions options)
```

<a id="hyper-ui-iformvalidator-1"></a>

## Hyper.UI.IFormValidator<TModel>

```csharp
public interface Hyper.UI.IFormValidator<TModel>
    Hyper.UI.FormErrors Validate(TModel model)
```

<a id="hyper-ui-iconname"></a>

## Hyper.UI.IconName

```csharp
public enum Hyper.UI.IconName
    public IconName()
    ArrowDown = 0
    ArrowLeft = 1
    ArrowRight = 2
    ArrowUp = 3
    Bell = 4
    Book = 5
    Calendar = 6
    Check = 7
    ChevronDown = 8
    ChevronLeft = 9
    ChevronRight = 10
    ChevronUp = 11
    Clock = 12
    Close = 13
    Code = 14
    Copy = 15
    Download = 16
    Edit = 17
    Error = 18
    ExternalLink = 19
    Eye = 20
    File = 21
    Filter = 22
    Folder = 23
    Gauge = 24
    Heart = 25
    Help = 26
    Home = 27
    Info = 28
    Layout = 29
    Link = 30
    Lock = 31
    Mail = 32
    Menu = 33
    Minus = 34
    Monitor = 35
    Moon = 36
    More = 37
    Pause = 38
    Play = 39
    Plus = 40
    Refresh = 41
    Search = 42
    Settings = 43
    Star = 44
    Sun = 45
    Terminal = 46
    Trash = 47
    Upload = 48
    User = 49
    Warning = 50
    Zap = 51
```

<a id="hyper-ui-kit"></a>

## Hyper.UI.Kit

```csharp
public static class Hyper.UI.Kit
    public static Hyper.Widget AdaptiveButton(Hyper.UI.SvgIcon icon, string label, Hyper.Expr? onPressed = null, Hyper.UI.ButtonVariant variant = Outline, Hyper.Command? command = null, Hyper.UI.SvgIcon? alternate = null)
    public static Hyper.Widget AppShell(Hyper.Widget title, Hyper.Widget navigation, Hyper.Widget body, Hyper.Widget? actions = null, Hyper.Key? key = null)
    public static Hyper.Widget AppShellFrame(Hyper.Widget header, System.Collections.Generic.IReadOnlyList<Hyper.Widget> navigation, Hyper.Widget body, string navigationLabel = "Main", Hyper.Key? key = null)
    public static Hyper.Widget Breadcrumbs(System.Collections.Generic.IReadOnlyList<Hyper.UI.Crumb> items, string label = "Breadcrumb", Hyper.Key? key = null)
    public static Hyper.Widget Button(Hyper.Widget label, Hyper.Expr? onPressed = null, Hyper.UI.ButtonVariant variant = Primary, Hyper.Command? command = null, Hyper.Key? key = null)
    public static Hyper.Widget Button(string label, Hyper.Expr? onPressed = null, Hyper.UI.ButtonVariant variant = Primary, Hyper.Command? command = null, Hyper.Key? key = null)
    public static Hyper.Widget Button(string label, [ClientLambda] System.Action onPressed, Hyper.UI.ButtonVariant variant = Primary, Hyper.Command? command = null, Hyper.Key? key = null)
    public static Hyper.Widget Card(Hyper.Widget child, Hyper.Key? key = null)
    public static Hyper.Widget Checkbox(Hyper.Signal<bool> bind, string label, Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget Checkbox(string name, string label, bool isChecked = false, string value = "true", Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget ChoiceSelect<TId>(Hyper.Signal<TId> bind, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> choices, string name, string? label = null, bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget ChoiceSelectMany<TId>(Hyper.Signal<TId[]> bind, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> choices, string name, int? max = null, string? label = null, bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget CodeBlock(Hyper.Widget code, string copyText, string? language = null, bool showCopy = true, string? title = null, Hyper.Key? key = null)
    public static Hyper.Widget CommandPalette(Hyper.Key key, Hyper.Signal<string> query, System.Collections.Generic.IReadOnlyList<Hyper.UI.PaletteCommand> commands, string title = "Command palette", string placeholder = "Type a command or search...", Hyper.Expr? onQuery = null, string emptyText = "No matching commands.", Hyper.Widget? header = null, System.Collections.Generic.IReadOnlyList<Hyper.Widget?>? actions = null)
    public static Hyper.Widget CommandPaletteList(Hyper.Key paletteKey, System.Collections.Generic.IReadOnlyList<Hyper.UI.PaletteCommand> commands, string emptyText = "No matching commands.", string? statusText = null)
    public static Hyper.Widget CompactDialog(Hyper.Key key, string title, Hyper.Widget body, System.Collections.Generic.IReadOnlyList<Hyper.Widget?>? actions = null)
    public static Hyper.Widget ConfirmDialog(Hyper.Key key, string title, string message, Hyper.Expr onConfirm, string confirmLabel = "Confirm", string cancelLabel = "Cancel", bool danger = true)
    public static Hyper.Widget DataGrid<T, TColumn>(System.Collections.Generic.IReadOnlyList<T> rows, System.Collections.Generic.IReadOnlyList<Hyper.UI.GridColumn<T, TColumn>> columns, Hyper.UI.GridQuery<TColumn> query, System.Func<Hyper.UI.GridQuery<TColumn>, Hyper.IRoute> link, System.Func<T, string> rowKey, Hyper.UI.GridPaging paging, System.Collections.Generic.IReadOnlyDictionary<TColumn, Hyper.UI.GridFilter>? filters = null, Hyper.UI.GridSelection? selection = null, Hyper.Widget? empty = null, Hyper.Key? key = null, Hyper.Length? maxHeight = null, string? filterFormId = null) where TColumn : struct, System.Enum
    public static Hyper.Widget DataList<T>(System.Collections.Generic.IReadOnlyList<T> rows, System.Collections.Generic.IReadOnlyList<Hyper.UI.DataColumn<T>> columns, System.Func<T, string>? rowKey = null, Hyper.Widget? empty = null, Hyper.Length? maxHeight = null, Hyper.Key? key = null)
    public static Hyper.Widget DateField(Hyper.Signal<System.DateOnly> bind, System.DateOnly? min = null, System.DateOnly? max = null, int? stepDays = null, string? name = null, Hyper.Expr? onSubmit = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, string? lang = null, Hyper.Key? key = null)
    public static Hyper.Widget DateRange(Hyper.Key key, string legend, Hyper.Signal<string> start, Hyper.Signal<string> end, string startLabel = "Start date", string endLabel = "End date", System.DateOnly? min = null, System.DateOnly? max = null, int? stepDays = null, bool allowOpenStart = true, bool allowOpenEnd = true, string? hint = null, string? error = null, bool disabled = false, bool readOnly = false, string? lang = null)
    public static Hyper.Widget Dialog(Hyper.Key key, string title, Hyper.Widget body, System.Collections.Generic.IReadOnlyList<Hyper.Widget?>? actions = null)
    public static Hyper.Widget Field(string label, Hyper.Widget control, string? hint = null, string? error = null, Hyper.Key? key = null, string? controlId = null)
    public static Hyper.Widget FieldAffix(Hyper.Widget field, string? prefix = null, string? suffix = null, Hyper.Key? key = null)
    public static Hyper.Widget FileField(string name, string? accept = null, bool multiple = false, bool disabled = false, bool required = false, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget Form(System.Collections.Generic.IReadOnlyList<Hyper.Widget?> children, Hyper.Expr onSubmit, Hyper.Space spacing = default(Hyper.Space), Hyper.Key? key = null)
    public static Hyper.Widget FormConflictNotice<TModel>(Hyper.UI.FormConflict<TModel> conflict, System.Func<TModel, Hyper.Widget> current, string title = "Someone else saved this record first", string description = "Your entries are still in the form. Compare them with the saved values below, change what you need, then save again to replace them.", Hyper.Key? key = null)
    public static Hyper.Widget FormField(string label, Hyper.UI.FieldPath path, Hyper.UI.FormAttempt attempt, Hyper.UI.FormErrors errors, string? modelValue = null, string? hint = null, string? placeholder = null, string? inputMode = null, bool required = false, Hyper.Key? key = null)
    public static Hyper.Widget FormOrderMarker(Hyper.UI.FieldPath collectionPath, string itemKey)
    public static Hyper.Widget FormPresenceMarker(Hyper.UI.FieldPath path)
    public static Hyper.Widget FormSummary(Hyper.UI.FormErrors errors, System.Func<Hyper.UI.FieldPath, string>? labelFor = null, string title = "Fix the following errors", Hyper.Key? key = null)
    public static Hyper.Widget FormTextInput(Hyper.UI.FieldPath path, string? value = null, string? placeholder = null, string? inputMode = null, bool required = false, bool invalid = false, string? describedBy = null, Hyper.Key? key = null)
    public static Hyper.Widget FormVersion(string version)
    public static Hyper.Widget GridDateRangeFilter(Hyper.UI.GridFilter filter, string label, string fromSuffix = "From", string toSuffix = "To", string? formId = null)
    public static Hyper.Widget GridEnumFilter(Hyper.UI.GridFilter filter, string label, System.Collections.Generic.IReadOnlyList<Hyper.ChoiceOption> options, string allLabel = "All", string? formId = null)
    public static Hyper.Widget GridFilterForm<TColumn>(Hyper.Key formId, Hyper.UI.GridQuery<TColumn> query, System.Func<Hyper.UI.GridQuery<TColumn>, Hyper.IRoute> link, System.Collections.Generic.IReadOnlyDictionary<TColumn, Hyper.UI.GridFilter>? filters = null) where TColumn : struct, System.Enum
    public static Hyper.Widget GridNumericRangeFilter(Hyper.UI.GridFilter filter, string label, string minSuffix = "Min", string maxSuffix = "Max", string? placeholderMin = "Min", string? placeholderMax = "Max", string? formId = null)
    public static Hyper.Widget GridTextFilter(Hyper.UI.GridFilter filter, string label, string? placeholder = null, string? formId = null)
    public static Hyper.Widget Headline(string text, Hyper.HeadingLevel level = H1, Hyper.Key? key = null)
    public static Hyper.Widget Icon(Hyper.UI.SvgIcon icon, double size = 16, string? label = null, Hyper.Key? key = null)
    public static Hyper.Widget IconButton(Hyper.UI.SvgIcon icon, string label, Hyper.Expr? onPressed = null, Hyper.UI.ButtonVariant variant = Ghost, Hyper.Command? command = null, Hyper.Key? key = null)
    public static Hyper.Widget InputField<T>(Hyper.Signal<T> bind, string? name = null, Hyper.Expr? onSubmit = null, bool disabled = false, bool readOnly = false, bool required = false, string? min = null, string? max = null, string? step = null, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget Label(string text, Hyper.Key? key = null)
    public static Hyper.Widget Menu(Hyper.Key key, string label, System.Collections.Generic.IReadOnlyList<Hyper.UI.MenuItem> items, Hyper.UI.ButtonVariant variant = Outline, bool openOnHover = false)
    public static Hyper.Widget Mono(string text, Hyper.TextStyle? style = null, Hyper.Key? key = null)
    public static Hyper.Widget NavItem(string label, Hyper.IRoute route, bool active, Hyper.Key? key = null, Hyper.UI.SvgIcon? icon = null, Hyper.LinkNavigation navigation = Document)
    public static Hyper.Widget NavItem(string label, string href, bool active, Hyper.Key? key = null, Hyper.UI.SvgIcon? icon = null, Hyper.LinkNavigation navigation = Document)
    public static Hyper.Widget Pager(Hyper.UI.GridPage page, Hyper.UI.GridPaging paging, System.Func<Hyper.UI.GridPage, Hyper.IRoute> link, System.Collections.Generic.IReadOnlyList<int>? pageSizes = null, string label = "Pagination", Hyper.Key? key = null)
    public static Hyper.Widget Pager<TColumn>(Hyper.UI.GridQuery<TColumn> query, Hyper.UI.GridPaging paging, System.Func<Hyper.UI.GridQuery<TColumn>, Hyper.IRoute> link, System.Collections.Generic.IReadOnlyList<int>? pageSizes = null, string label = "Pagination", Hyper.Key? key = null) where TColumn : struct, System.Enum
    public static Hyper.Widget Panel(string title, Hyper.Widget child, Hyper.Widget? trailing = null, Hyper.Key? key = null)
    public static Hyper.Widget Popover(Hyper.Key key, Hyper.Widget trigger, Hyper.Widget content, Hyper.UI.ButtonVariant variant = Outline, bool openOnHover = false)
    public static Hyper.Widget PostForm(Hyper.IRoute action, System.Collections.Generic.IReadOnlyList<Hyper.Widget?> children, Hyper.Space spacing = default(Hyper.Space), Hyper.Key? key = null, Hyper.UI.FormState state = Clean, bool multipart = false)
    public static Hyper.Widget Progress(string label, double? value = null, double max = 100, Hyper.Key? key = null)
    public static Hyper.Widget Prose(Hyper.Widget child, Hyper.Key? key = null)
    public static Hyper.Widget RadioGroup(Hyper.Signal<string> bind, System.Collections.Generic.IReadOnlyList<Hyper.ChoiceOption> options, string name, string? label = null, bool disabled = false, Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget RadioGroup(string name, System.Collections.Generic.IReadOnlyList<Hyper.ChoiceOption> options, string? selected = null, string? label = null, bool disabled = false, Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget RouteTabs(System.Collections.Generic.IReadOnlyList<Hyper.UI.RouteTab> tabs, string label, Hyper.Key? key = null)
    public static Hyper.Widget Rule()
    public static Hyper.Widget SearchChoice<TId>(Hyper.Signal<TId> bind, Hyper.UI.Choice<TId>? selected, string name, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> choices, string? label = null, string? placeholder = null, string emptyText = "No matching options.", bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget SearchChoice<TId>(Hyper.Signal<TId> bind, Hyper.UI.Choice<TId>? selected, string name, System.Func<Hyper.UI.ChoiceQuery, Hyper.IRoute> lookup, string? label = null, string? placeholder = null, string emptyText = "No matching options.", int limit = 20, int debounceMs = 150, bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget SearchChoiceMany<TId>(Hyper.Signal<TId[]> bind, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> selected, string name, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> choices, int? max = null, string? label = null, string? placeholder = null, string emptyText = "No matching options.", bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget SearchChoiceMany<TId>(Hyper.Signal<TId[]> bind, System.Collections.Generic.IReadOnlyList<Hyper.UI.Choice<TId>> selected, string name, System.Func<Hyper.UI.ChoiceQuery, Hyper.IRoute> lookup, int? max = null, string? label = null, string? placeholder = null, string emptyText = "No matching options.", int limit = 20, int debounceMs = 150, bool required = false, bool invalid = false, Hyper.Key? key = null) where TId : notnull
    public static Hyper.Widget SearchChoiceOptions<TId>(Hyper.Key key, Hyper.UI.ChoicePage<TId> page, string? queryText = null, string? selectedId = null, string emptyText = "No matching options.") where TId : notnull
    public static Hyper.Widget Select(Hyper.Signal<string> bind, System.Collections.Generic.IReadOnlyList<Hyper.ChoiceOption> options, string? name = null, bool disabled = false, bool required = false, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget Select(string name, System.Collections.Generic.IReadOnlyList<Hyper.ChoiceOption> options, string? selected = null, bool disabled = false, bool required = false, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget Sheet(Hyper.Key key, string title, Hyper.Widget body, System.Collections.Generic.IReadOnlyList<Hyper.Widget?>? actions = null, Hyper.UI.SheetPlacement placement = Center)
    public static Hyper.Widget SiteFooter(Hyper.Widget child, Hyper.Key? key = null)
    public static Hyper.Widget SiteGallery(System.Collections.Generic.IReadOnlyList<Hyper.Widget> items, Hyper.Key? key = null)
    public static Hyper.Widget SiteHeader(Hyper.Widget brand, System.Collections.Generic.IReadOnlyList<Hyper.UI.SiteLink> links, Hyper.Key? key = null)
    public static Hyper.Widget SiteHero(Hyper.Widget content, Hyper.Widget media, Hyper.UI.SiteHeroLayout layout = Split, Hyper.Key? key = null)
    public static Hyper.Widget SiteSection(Hyper.Widget child, bool fullBleed = false, Hyper.Key? key = null)
    public static Hyper.Widget StatusDot(Hyper.UI.Status status, string text, Hyper.Key? key = null)
    public static Hyper.Widget SubmitButton(string label, Hyper.UI.ButtonVariant variant = Primary, Hyper.Key? key = null, string? name = null, string? value = null)
    public static Hyper.Widget Switch(Hyper.Signal<bool> bind, string label, Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget Switch(string name, string label, bool isChecked = false, string value = "true", Hyper.Key? key = null, bool invalid = false)
    public static Hyper.Widget Tabs(Hyper.Key key, Hyper.Signal<string> selected, System.Collections.Generic.IReadOnlyList<Hyper.UI.TabPanel> tabs, string label)
    public static Hyper.Widget Tabular(string text, Hyper.TextStyle? style = null, Hyper.Key? key = null)
    public static Hyper.Widget TextArea(Hyper.Signal<string> bind, int rows = 3, string? placeholder = null, string? name = null, int? maxLength = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget TextArea(string name, string? value = null, int rows = 3, string? placeholder = null, int? maxLength = null, bool disabled = false, bool readOnly = false, bool required = false, bool invalid = false, Hyper.Key? key = null)
    public static Hyper.Widget TextField(Hyper.Signal<string> bind, string? placeholder = null, Hyper.Expr? onSubmit = null, Hyper.InputType type = default(Hyper.InputType), string? name = null, string? autocomplete = null, bool invalid = false, Hyper.Key? key = null, bool disabled = false, bool readOnly = false, bool required = false, string? pattern = null, string? min = null, string? max = null, string? step = null)
    public static Hyper.Widget TextField(string name, Hyper.InputType type = default(Hyper.InputType), string? value = null, string? placeholder = null, string? autocomplete = null, bool invalid = false, Hyper.Key? key = null, bool disabled = false, bool readOnly = false, bool required = false, string? pattern = null, string? min = null, string? max = null, string? step = null)
    public static Hyper.Widget ThemeToggle(Hyper.UI.ButtonVariant variant = Ghost, Hyper.Key? key = null, bool iconOnly = false)
    public static Hyper.Widget Toast(Hyper.Key key, string message, Hyper.UI.Status status = Neutral, string? title = null, string? actionLabel = null, Hyper.Expr? onAction = null, int durationMs = 5000, bool dismissible = true)
    public static Hyper.Widget ToastRegion(Hyper.Key key, System.Collections.Generic.IReadOnlyList<Hyper.Widget?>? toasts = null, string label = "Notifications", int maxVisible = 5)
    public static Hyper.Widget Tooltip(Hyper.Key key, Hyper.Widget trigger, string text)
    public static Hyper.Widget Tree(Hyper.Key key, System.Collections.Generic.IReadOnlyList<Hyper.UI.TreeNode> nodes, string label)
    public static Hyper.Widget TreeChildren(Hyper.Key parentKey, System.Collections.Generic.IReadOnlyList<Hyper.UI.TreeNode> children, int parentLevel = 1)
    public static Hyper.Widget WithDensity(Hyper.UI.Density density, Hyper.Widget child)
```

<a id="hyper-ui-kitstyles"></a>

## Hyper.UI.KitStyles

```csharp
public static class Hyper.UI.KitStyles
    public static Hyper.StyleSlot Card { get; }
    public static Hyper.LengthToken CardPaddingInline { get; }
    public static Hyper.StyleContract Contract { get; }
    public static Hyper.ThemeData UseBoxedCards(this Hyper.ThemeData theme)
    public static Hyper.ThemeData UseRuledCards(this Hyper.ThemeData theme)
```

<a id="hyper-ui-lazybatch"></a>

## Hyper.UI.LazyBatch

```csharp
public static class Hyper.UI.LazyBatch
    public static Hyper.UI.LazyBatch<T> Offset<T>(System.Collections.Generic.IEnumerable<T> source, int offset, int size)
```

<a id="hyper-ui-lazybatch-1"></a>

## Hyper.UI.LazyBatch<T>

```csharp
public sealed record Hyper.UI.LazyBatch<T> : System.IEquatable<Hyper.UI.LazyBatch<T>>
    public LazyBatch(System.Collections.Generic.IReadOnlyList<T> Items, string? Cursor)
    public string? Cursor { get; init; }
    public System.Collections.Generic.IReadOnlyList<T> Items { get; init; }
    public Hyper.UI.LazyBatch<T> <Clone>$()
    public void Deconstruct(out System.Collections.Generic.IReadOnlyList<T> Items, out string? Cursor)
    public bool Equals(Hyper.UI.LazyBatch<T>? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.LazyBatch<T>? left, Hyper.UI.LazyBatch<T>? right)
    public static bool operator !=(Hyper.UI.LazyBatch<T>? left, Hyper.UI.LazyBatch<T>? right)
```

<a id="hyper-ui-lazycolumn-1"></a>

## Hyper.UI.LazyColumn<T>

```csharp
public sealed record Hyper.UI.LazyColumn<T> : System.IEquatable<Hyper.UI.LazyColumn<T>>
    public LazyColumn(Hyper.Key Key, System.Func<T, Hyper.Widget> Row, System.Func<string, Hyper.IRoute> LoadMore)
    public Hyper.Widget? Empty { get; init; }
    public Hyper.Key Key { get; init; }
    public System.Func<string, Hyper.IRoute> LoadMore { get; init; }
    public string MoreLabel { get; init; }
    public System.Func<T, Hyper.Widget> Row { get; init; }
    public Hyper.Space Spacing { get; init; }
    public Hyper.UI.LazyColumn<T> <Clone>$()
    public void Deconstruct(out Hyper.Key Key, out System.Func<T, Hyper.Widget> Row, out System.Func<string, Hyper.IRoute> LoadMore)
    public bool Equals(Hyper.UI.LazyColumn<T>? other)
    public override bool Equals(object? obj)
    public Hyper.Widget First(Hyper.UI.LazyBatch<T> batch, string version = "")
    public override int GetHashCode()
    public Hyper.Patch Next(string cursor, Hyper.UI.LazyBatch<T> batch, string version = "")
    public override string ToString()
    public static bool operator ==(Hyper.UI.LazyColumn<T>? left, Hyper.UI.LazyColumn<T>? right)
    public static bool operator !=(Hyper.UI.LazyColumn<T>? left, Hyper.UI.LazyColumn<T>? right)
```

<a id="hyper-ui-menuitem"></a>

## Hyper.UI.MenuItem

```csharp
public sealed record Hyper.UI.MenuItem : System.IEquatable<Hyper.UI.MenuItem>
    public MenuItem(string Label, Hyper.Expr? OnPressed = null)
    public bool Danger { get; init; }
    public string? Href { get; init; }
    public Hyper.Key? Key { get; init; }
    public string Label { get; init; }
    public Hyper.LinkNavigation Navigation { get; init; }
    public Hyper.Expr? OnPressed { get; init; }
    public Hyper.UI.MenuItem <Clone>$()
    public void Deconstruct(out string Label, out Hyper.Expr? OnPressed)
    public bool Equals(Hyper.UI.MenuItem? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public static Hyper.UI.MenuItem Link(string label, Hyper.IRoute route, Hyper.LinkNavigation navigation = Document, Hyper.Key? key = null)
    public static Hyper.UI.MenuItem Link(string label, string href, Hyper.LinkNavigation navigation = Document, Hyper.Key? key = null)
    public override string ToString()
    public static bool operator ==(Hyper.UI.MenuItem? left, Hyper.UI.MenuItem? right)
    public static bool operator !=(Hyper.UI.MenuItem? left, Hyper.UI.MenuItem? right)
```

<a id="hyper-ui-motionstyles"></a>

## Hyper.UI.MotionStyles

```csharp
public static class Hyper.UI.MotionStyles
    public static Hyper.NumberToken EntryScale { get; }
    public static Hyper.ThemeData Fluid { get; }
    public static Hyper.ThemeData Gentle { get; }
    public static Hyper.ThemeData Instant { get; }
    public static Hyper.ThemeData Mechanical { get; }
    public static Hyper.ThemeData Precise { get; }
    public static Hyper.KeywordToken PressOffset { get; }
    public static Hyper.KeywordToken PressScale { get; }
    public static Hyper.KeywordToken Profile { get; }
    public static Hyper.ThemeData Relaxed { get; }
```

<a id="hyper-ui-palettecommand"></a>

## Hyper.UI.PaletteCommand

```csharp
public sealed record Hyper.UI.PaletteCommand : System.IEquatable<Hyper.UI.PaletteCommand>
    public PaletteCommand(string Label, Hyper.Expr? OnPressed = null)
    public string? Description { get; init; }
    public bool Disabled { get; init; }
    public string? Group { get; init; }
    public string? Href { get; init; }
    public Hyper.UI.SvgIcon? Icon { get; init; }
    public Hyper.Key? Key { get; init; }
    public string Label { get; init; }
    public Hyper.LinkNavigation Navigation { get; init; }
    public Hyper.Expr? OnPressed { get; init; }
    public string? Shortcut { get; init; }
    public Hyper.UI.PaletteCommand <Clone>$()
    public static Hyper.UI.PaletteCommand Action(string label, Hyper.Expr? onPressed, string? description = null, string? group = null, string? shortcut = null, Hyper.UI.SvgIcon? icon = null, bool disabled = false, Hyper.Key? key = null)
    public void Deconstruct(out string Label, out Hyper.Expr? OnPressed)
    public bool Equals(Hyper.UI.PaletteCommand? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public static Hyper.UI.PaletteCommand Link(string label, Hyper.IRoute route, Hyper.LinkNavigation navigation = Document, string? description = null, string? group = null, string? shortcut = null, Hyper.UI.SvgIcon? icon = null, bool disabled = false, Hyper.Key? key = null)
    public static Hyper.UI.PaletteCommand Link(string label, string href, Hyper.LinkNavigation navigation = Document, string? description = null, string? group = null, string? shortcut = null, Hyper.UI.SvgIcon? icon = null, bool disabled = false, Hyper.Key? key = null)
    public override string ToString()
    public static bool operator ==(Hyper.UI.PaletteCommand? left, Hyper.UI.PaletteCommand? right)
    public static bool operator !=(Hyper.UI.PaletteCommand? left, Hyper.UI.PaletteCommand? right)
```

<a id="hyper-ui-routetab"></a>

## Hyper.UI.RouteTab

```csharp
public sealed record Hyper.UI.RouteTab : System.IEquatable<Hyper.UI.RouteTab>
    public RouteTab(string Label, string Href, bool Active)
    public bool Active { get; init; }
    public string Href { get; init; }
    public string Label { get; init; }
    public Hyper.UI.RouteTab <Clone>$()
    public void Deconstruct(out string Label, out string Href, out bool Active)
    public bool Equals(Hyper.UI.RouteTab? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public static Hyper.UI.RouteTab To(string label, Hyper.IRoute route, bool active)
    public override string ToString()
    public static bool operator ==(Hyper.UI.RouteTab? left, Hyper.UI.RouteTab? right)
    public static bool operator !=(Hyper.UI.RouteTab? left, Hyper.UI.RouteTab? right)
```

<a id="hyper-ui-sheetplacement"></a>

## Hyper.UI.SheetPlacement

```csharp
public enum Hyper.UI.SheetPlacement
    public SheetPlacement()
    Center = 0
    End = 1
```

<a id="hyper-ui-siteherolayout"></a>

## Hyper.UI.SiteHeroLayout

```csharp
public enum Hyper.UI.SiteHeroLayout
    public SiteHeroLayout()
    Overlay = 1
    Split = 0
```

<a id="hyper-ui-sitelink"></a>

## Hyper.UI.SiteLink

```csharp
public sealed record Hyper.UI.SiteLink : System.IEquatable<Hyper.UI.SiteLink>
    public SiteLink(string Label, Hyper.IRoute Route)
    public string Label { get; init; }
    public Hyper.IRoute Route { get; init; }
    public Hyper.UI.SiteLink <Clone>$()
    public void Deconstruct(out string Label, out Hyper.IRoute Route)
    public bool Equals(Hyper.UI.SiteLink? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.SiteLink? left, Hyper.UI.SiteLink? right)
    public static bool operator !=(Hyper.UI.SiteLink? left, Hyper.UI.SiteLink? right)
```

<a id="hyper-ui-sortdirection"></a>

## Hyper.UI.SortDirection

```csharp
public enum Hyper.UI.SortDirection
    public SortDirection()
    Ascending = 1
    Descending = 2
    None = 0
```

<a id="hyper-ui-status"></a>

## Hyper.UI.Status

```csharp
public enum Hyper.UI.Status
    public Status()
    Danger = 3
    Neutral = 0
    Success = 1
    Warning = 2
```

<a id="hyper-ui-svgicon"></a>

## Hyper.UI.SvgIcon

```csharp
public sealed class Hyper.UI.SvgIcon
    public string ViewBox { get; }
    public static Hyper.UI.SvgIcon FromShapes(string viewBox, System.Collections.Generic.IReadOnlyList<Hyper.SvgNode> shapes)
    public static Hyper.UI.SvgIcon Parse(string svg)
    public static implicit operator Hyper.UI.SvgIcon(Hyper.UI.IconName icon)
```

<a id="hyper-ui-tabpanel"></a>

## Hyper.UI.TabPanel

```csharp
public sealed record Hyper.UI.TabPanel : System.IEquatable<Hyper.UI.TabPanel>
    public TabPanel(string Value, string Label, Hyper.Widget Content)
    public Hyper.Widget Content { get; init; }
    public string Label { get; init; }
    public string Value { get; init; }
    public Hyper.UI.TabPanel <Clone>$()
    public void Deconstruct(out string Value, out string Label, out Hyper.Widget Content)
    public bool Equals(Hyper.UI.TabPanel? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.TabPanel? left, Hyper.UI.TabPanel? right)
    public static bool operator !=(Hyper.UI.TabPanel? left, Hyper.UI.TabPanel? right)
```

<a id="hyper-ui-textroles"></a>

## Hyper.UI.TextRoles

```csharp
public static class Hyper.UI.TextRoles
    public static Hyper.TextRole Body { get; }
    public static Hyper.TextRole Display { get; }
    public static Hyper.TextRole Headline { get; }
    public static Hyper.TextRole Small { get; }
    public static Hyper.TextRole Title { get; }
```

<a id="hyper-ui-textstyles"></a>

## Hyper.UI.TextStyles

```csharp
public static class Hyper.UI.TextStyles
    public static Hyper.TextStyle get_Body()
    public static Hyper.TextStyle get_Display()
    public static Hyper.TextStyle get_Headline()
    public static Hyper.TextStyle get_Muted()
    public static Hyper.TextStyle get_Small()
    public static Hyper.TextStyle get_Title()
```

<a id="hyper-ui-textstyles-extension(hyper-textstyle)"></a>

## Hyper.UI.TextStyles.extension(Hyper.TextStyle)

```csharp
public static class Hyper.UI.TextStyles.extension(Hyper.TextStyle)
    public static Hyper.TextStyle Body { get; }
    public static Hyper.TextStyle Display { get; }
    public static Hyper.TextStyle Headline { get; }
    public static Hyper.TextStyle Muted { get; }
    public static Hyper.TextStyle Small { get; }
    public static Hyper.TextStyle Title { get; }
```

<a id="hyper-ui-tokens"></a>

## Hyper.UI.Tokens

```csharp
public static class Hyper.UI.Tokens
    public static Hyper.LengthToken CardPadding { get; }
    public static Hyper.LengthToken ControlHeight { get; }
    public static Hyper.LengthToken ControlPadding { get; }
    public static Hyper.KeywordToken CornerShape { get; }
    public static Hyper.FontToken Heading { get; }
    public static Hyper.KeywordToken IndicatorStyle { get; }
    public static Hyper.KeywordToken LabelStyle { get; }
    public static Hyper.FontToken Mono { get; }
    public static Hyper.FontToken Sans { get; }
    public static Hyper.LengthToken SiteGalleryMinimum { get; }
    public static Hyper.KeywordToken SiteGalleryRatio { get; }
    public static Hyper.LengthToken SiteGap { get; }
    public static Hyper.LengthToken SiteGutter { get; }
    public static Hyper.KeywordToken SiteHeroRatio { get; }
    public static Hyper.LengthToken SiteMeasure { get; }
    public static Hyper.KeywordToken SiteOverlayRatio { get; }
    public static Hyper.LengthToken SiteSectionPadding { get; }
    public static Hyper.LengthToken TouchTarget { get; }
```

<a id="hyper-ui-treenode"></a>

## Hyper.UI.TreeNode

```csharp
public sealed record Hyper.UI.TreeNode : System.IEquatable<Hyper.UI.TreeNode>
    public TreeNode(Hyper.Key Key, string Label)
    public System.Collections.Generic.IReadOnlyList<Hyper.UI.TreeNode> Children { get; init; }
    public bool Expanded { get; init; }
    public bool HasChildren { get; init; }
    public string? Href { get; init; }
    public Hyper.UI.SvgIcon? Icon { get; init; }
    public bool IsBranch { get; }
    public Hyper.Key Key { get; init; }
    public string Label { get; init; }
    public Hyper.IRoute? LoadChildren { get; init; }
    public bool Loaded { get; init; }
    public Hyper.LinkNavigation Navigation { get; init; }
    public Hyper.Expr? OnSelect { get; init; }
    public Hyper.Expr? OnToggle { get; init; }
    public bool Selected { get; init; }
    public Hyper.UI.TreeNode <Clone>$()
    public void Deconstruct(out Hyper.Key Key, out string Label)
    public bool Equals(Hyper.UI.TreeNode? other)
    public override bool Equals(object? obj)
    public override int GetHashCode()
    public override string ToString()
    public static bool operator ==(Hyper.UI.TreeNode? left, Hyper.UI.TreeNode? right)
    public static bool operator !=(Hyper.UI.TreeNode? left, Hyper.UI.TreeNode? right)
```

<a id="hyper-ui-virtualcolumn-1"></a>

## Hyper.UI.VirtualColumn<T>

```csharp
public sealed record Hyper.UI.VirtualColumn<T> : System.IEquatable<Hyper.UI.VirtualColumn<T>>
    public VirtualColumn(Hyper.Key Key, System.Func<T, Hyper.Widget> Row, int RowHeight, Hyper.IRoute Load)
    public int InitialCount { get; init; }
    public Hyper.Key Key { get; init; }
    public Hyper.IRoute Load { get; init; }
    public int Overscan { get; init; }
    public System.Func<T, Hyper.Widget> Row { get; init; }
    public int RowHeight { get; init; }
    public bool VariableHeight { get; init; }
    public Hyper.UI.VirtualColumn<T> <Clone>$()
    public void Deconstruct(out Hyper.Key Key, out System.Func<T, Hyper.Widget> Row, out int RowHeight, out Hyper.IRoute Load)
    public bool Equals(Hyper.UI.VirtualColumn<T>? other)
    public override bool Equals(object? obj)
    public Hyper.Widget First(int total, System.Func<int, int, System.Collections.Generic.IReadOnlyList<T>> read, string version = "")
    public override int GetHashCode()
    public Hyper.Patch Next(int first, int count, int request, int total, System.Func<int, int, System.Collections.Generic.IReadOnlyList<T>> read, string version = "")
    public override string ToString()
    public static bool operator ==(Hyper.UI.VirtualColumn<T>? left, Hyper.UI.VirtualColumn<T>? right)
    public static bool operator !=(Hyper.UI.VirtualColumn<T>? left, Hyper.UI.VirtualColumn<T>? right)
```

