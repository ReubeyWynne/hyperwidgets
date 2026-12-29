using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hyper.Generators;

/// <summary>A server value inside a translated lambda. It is evaluated on every render and written as a JSON literal.</summary>
/// <param name="Expression">The C# expression, as the source wrote it.</param>
/// <param name="SignalRef">The value is a <c>Signal&lt;T&gt;</c>, which goes in as <c>$name</c> instead of JSON.</param>
/// <param name="Format">A format string from an interpolation, such as <c>F2</c>.</param>
/// <param name="RouteUrl">The value is an <c>IRoute</c>, and its <c>Url</c> goes in as a JSON string.</param>
/// <param name="RouteVerb">The value is an <c>IRoute</c>, and its checked verb goes in as the action name.</param>
/// <param name="Stream">With <paramref name="RouteVerb"/>, the route opens a stream, so its verb must be GET.</param>
internal sealed record ClientHole(ExpressionSyntax Expression, bool SignalRef, string? Format, bool RouteUrl = false, bool RouteVerb = false, bool Stream = false, ExpressionSyntax? Route = null);

/// <summary>
/// A lambda translated into a Datastar expression: static parts with a server value between each pair.
/// <see cref="Parts"/> always has one more element than <see cref="Holes"/>.
/// </summary>
internal sealed record ClientCodeResult(IReadOnlyList<string> Parts, IReadOnlyList<ClientHole> Holes, string? Error);

/// <summary>
/// Translates a small subset of C# into a Datastar expression. Signals groups, <c>Signal&lt;T&gt;.Value</c>, typed DOM
/// objects, HTTP actions, declared action plugins, operators, conditionals and string interpolation translate. Any
/// part that doesn't touch the browser is a server value: a constant goes in as a literal, and anything else becomes
/// a hole that is written as JSON at run time. Everything else is an error that names the construct.
/// </summary>
internal sealed class ClientTranslator(SemanticModel model, CancellationToken ct)
{
    private const char HoleStart = '\u0001';
    private const char HoleEnd = '\u0002';

    private readonly List<ClientHole> holes = [];
    private ImmutableParameters parameters = ImmutableParameters.Empty;
    private string? error;

    /// <summary>Whether a parameter of this method takes a lambda that the generator translates.</summary>
    public static bool IsClientLambdaParameter(IParameterSymbol? parameter) =>
        parameter is not null && parameter.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Hyper.ClientLambdaAttribute");

    /// <summary>The parameter that an argument binds to, by name or by position.</summary>
    public static IParameterSymbol? ParameterFor(IMethodSymbol method, ArgumentSyntax argument)
    {
        if (argument.NameColon is { } nameColon)
            return method.Parameters.FirstOrDefault(p => p.Name == nameColon.Name.Identifier.Text);
        if (argument.Parent is not ArgumentListSyntax list) return null;
        var index = list.Arguments.IndexOf(argument);
        if (index < 0) return null;
        if (index >= method.Parameters.Length) return method.Parameters.LastOrDefault(p => p.IsParams);
        return method.Parameters[index];
    }

    /// <summary>Whether an argument is a lambda for a translated parameter.</summary>
    public static bool IsClientLambdaArgument(SemanticModel model, ArgumentSyntax argument, CancellationToken ct) =>
        argument.Expression is LambdaExpressionSyntax
        && argument.Parent?.Parent is InvocationExpressionSyntax invocation
        && ResolveClientCall(model, invocation, ct) is { } method
        && IsClientLambdaParameter(ParameterFor(method, argument));

    /// <summary>
    /// A call whose lambda uses a member from another generator may not bind yet. Fall back to the unique overload
    /// whose client lambda parameters match the supplied lambdas.
    /// </summary>
    public static IMethodSymbol? ResolveClientCall(SemanticModel model, InvocationExpressionSyntax invocation, CancellationToken ct)
    {
        var info = model.GetSymbolInfo(invocation, ct);
        // The generated IRoute implementation is absent in the semantic model. Bind the Func<Expr> overload
        // that the final compiler will see for an expression-bodied Js lambda returning Call(...).
        if (invocation.ArgumentList.Arguments is [{ Expression: ParenthesizedLambdaExpressionSyntax
                { ParameterList.Parameters.Count: 0, ExpressionBody: InvocationExpressionSyntax send } }] &&
            RequestCandidate(model.GetSymbolInfo(send, ct)) is { } request && IsRouteRequest(request) &&
            send.ArgumentList.Arguments.FirstOrDefault() is { } route &&
            IsRouteType(model.GetTypeInfo(route.Expression, ct).Type))
        {
            var js = info.Symbol as IMethodSymbol ?? info.CandidateSymbols.OfType<IMethodSymbol>()
                .FirstOrDefault(m => IsType(m.ContainingType, "Hyper.Widgets") && m.Name == "Js");
            if (js is not null && IsType(js.ContainingType, "Hyper.Widgets") && js.Name == "Js" &&
                model.Compilation.GetTypeByMetadataName("Hyper.Expr") is { } expr)
                return js.ContainingType.GetMembers("Js").OfType<IMethodSymbol>().Single(m => m.Arity == 1).Construct(expr);
        }
        if (info.Symbol is IMethodSymbol bound) return bound;
        if (info.Symbol is not null) return null;

        IMethodSymbol? match = null;
        foreach (var candidate in info.CandidateSymbols)
        {
            if (candidate is not IMethodSymbol method || method.TypeArguments.Any(t => t.TypeKind == TypeKind.TypeParameter))
                continue;
            if (!invocation.ArgumentList.Arguments.All(a => a.Expression is not LambdaExpressionSyntax lambda
                || (ParameterFor(method, a) is { } p && IsClientLambdaParameter(p)
                    && p.Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke }
                    && invoke.Parameters.Length == (lambda is ParenthesizedLambdaExpressionSyntax list ? list.ParameterList.Parameters.Count : 1))))
                continue;
            if (match is not null) return null;
            match = method;
        }
        return match;
    }

    public ClientCodeResult Translate(LambdaExpressionSyntax lambda)
    {
        holes.Clear();
        error = null;
        parameters = new ImmutableParameters(lambda switch
        {
            SimpleLambdaExpressionSyntax simple => [model.GetDeclaredSymbol(simple.Parameter, ct)],
            ParenthesizedLambdaExpressionSyntax p => p.ParameterList.Parameters.Select(x => model.GetDeclaredSymbol(x, ct)).ToArray(),
            _ => [],
        });
        if (parameters.Symbols.Length > 1) Fail("a translated lambda can have one parameter at most: the event object.");

        string code;
        if (lambda.Block is { } block)
            code = block.Statements.Count == 0 ? "void 0" : string.Join("; ", block.Statements.Select(TopStatement));
        else if (lambda.ExpressionBody is { } body)
            code = Unwrap(Expression(body));
        else
            code = "void 0";

        return new ClientCodeResult(StripIndexes(code), holes.ToList(), error);
    }

    /// <summary>Splits the code at the hole markers, dropping the index that each marker holds.</summary>
    private static List<string> StripIndexes(string code)
    {
        var parts = new List<string>();
        var sb = new StringBuilder();
        var i = 0;
        while (i < code.Length)
        {
            if (code[i] == HoleStart)
            {
                parts.Add(sb.ToString());
                sb.Clear();
                i = code.IndexOf(HoleEnd, i) + 1;
                continue;
            }
            sb.Append(code[i++]);
        }
        parts.Add(sb.ToString());
        return parts;
    }

    private void Fail(string reason) => error ??= reason;

    private string Fail(SyntaxNode node, string reason)
    {
        Fail($"'{Short(node)}' {reason}");
        return "null";
    }

    private static string Short(SyntaxNode node)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(node.ToString(), @"\s+", " ");
        return text.Length > 60 ? text[..57] + "..." : text;
    }

    // Statements. Datastar runs an action as a list of expressions, so a block becomes a comma expression and an if
    // statement becomes && or a conditional.

    private string TopStatement(StatementSyntax statement) => Unwrap(Statement(statement));

    private string Statement(StatementSyntax statement) => statement switch
    {
        ExpressionStatementSyntax e => Expression(e.Expression),
        BlockSyntax { Statements.Count: 0 } => "void 0",
        BlockSyntax b => "(" + string.Join(", ", b.Statements.Select(s => Unwrap(Statement(s)))) + ")",
        IfStatementSyntax { Else: null } i => $"({Expression(i.Condition)} && {Statement(i.Statement)})",
        IfStatementSyntax i => $"({Expression(i.Condition)} ? {Statement(i.Statement)} : {Statement(i.Else!.Statement)})",
        _ => Fail(statement, "isn't supported in a translated lambda. Use expressions, blocks and if statements."),
    };

    private static string Unwrap(string code) =>
        code.Length > 1 && code[0] == '(' && code[^1] == ')' && Balanced(code[1..^1]) ? code[1..^1] : code;

    private static bool Balanced(string code)
    {
        var depth = 0;
        var quote = '\0';
        for (var i = 0; i < code.Length; i++)
        {
            var c = code[i];
            if (quote != '\0')
            {
                if (c == '\\') i++;
                else if (c == quote) quote = '\0';
                continue;
            }
            if (c is '"' or '\'') quote = c;
            else if (c == '(') depth++;
            else if (c == ')' && --depth < 0) return false;
        }
        return depth == 0;
    }

    // Expressions

    private string Expression(ExpressionSyntax e)
    {
        ct.ThrowIfCancellationRequested();
        if (!IsClient(e)) return ServerValue(e, signalRef: false, format: null);

        switch (e)
        {
            case ParenthesizedExpressionSyntax p:
                return "(" + Unwrap(Expression(p.Expression)) + ")";
            case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } bang:
                return Expression(bang.Operand);
            case CastExpressionSyntax cast:
                return PreservesValue(cast)
                    ? Expression(cast.Expression)
                    : Fail(cast, "uses a cast whose conversion can't be preserved in JavaScript.");
            case IdentifierNameSyntax id when IsLambdaParameter(id):
                return "evt";
            case MemberAccessExpressionSyntax member:
                return Member(member, member.Expression, member.Name);
            case ConditionalAccessExpressionSyntax conditional:
                return ConditionalAccess(conditional);
            case ElementAccessExpressionSyntax element:
                return Element(element, Expression(element.Expression));
            case InvocationExpressionSyntax invocation:
                return Invocation(invocation, receiverCode: null);
            case BinaryExpressionSyntax binary:
                return Binary(binary);
            case PrefixUnaryExpressionSyntax prefix:
                return Prefix(prefix);
            case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression):
                return "(" + SignalTarget(postfix.Operand) + postfix.OperatorToken.Text + ")";
            case ConditionalExpressionSyntax c:
                return $"({Expression(c.Condition)} ? {Expression(c.WhenTrue)} : {Expression(c.WhenFalse)})";
            case AssignmentExpressionSyntax assignment:
                return Assignment(assignment);
            case InterpolatedStringExpressionSyntax interpolated:
                return Interpolated(interpolated);
            case BaseObjectCreationExpressionSyntax creation when IsType(model.GetTypeInfo(creation, ct).Type, "Hyper.CssStyle"):
                return CssObject(creation);
            case IdentifierNameSyntax id:
                return Member(id, receiver: null, id);
            default:
                return Fail(e, "can't be translated.");
        }
    }

    /// <summary>A part that doesn't touch the browser: a constant becomes a literal, anything else a hole.</summary>
    private string ServerValue(ExpressionSyntax e, bool signalRef, string? format, bool routeUrl = false, bool routeVerb = false, bool stream = false, ExpressionSyntax? route = null)
    {
        var constant = model.GetConstantValue(e, ct);
        if (constant.HasValue && !signalRef && format is null) return Literal(constant.Value);
        var type = model.GetTypeInfo(e, ct).Type;
        if (type is ITypeSymbol { IsAnonymousType: true }) return Fail(e, "has an anonymous type, which can't be written as a server value.");
        if (TemplateGenerator.Types.IsWidget(type)) return Fail(e, "is a widget, which can't be used in a translated lambda.");
        if (type is INamedTypeSymbol { TypeKind: TypeKind.Delegate }) return Fail(e, "is a delegate, which can't be used in a translated lambda.");
        holes.Add(new ClientHole(e, signalRef, format, routeUrl, routeVerb, stream, route));
        return $"{HoleStart}{holes.Count - 1}{HoleEnd}";
    }

    /// <summary>A literal. Strings use double quotes, with <c>@</c>, <c>$</c> and the backtick escaped as the runtime does.</summary>
    public static string Literal(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        string s => JsString(s),
        char c => JsString(c.ToString()),
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
        _ => JsString(value.ToString() ?? ""),
    };

    public static string JsString(string value)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '@' or '$' or '`' or '<' or '>' or '&' or '\'':
                case < ' ':
                case '\u2028' or '\u2029':
                    sb.Append("\\u").Append(((int)c).ToString("x4")); break;
                default: sb.Append(c); break;
            }
        }
        return sb.Append('"').ToString();
    }

    private bool IsLambdaParameter(IdentifierNameSyntax id) =>
        model.GetSymbolInfo(id, ct).Symbol is IParameterSymbol p && parameters.Contains(p);

    /// <summary>
    /// Whether an expression touches the browser: the lambda's parameter, a signal, a DOM object, a browser value, an
    /// action, an assignment or a style object. Anything else runs on the server.
    /// </summary>
    private bool IsClient(SyntaxNode e)
    {
        foreach (var node in e.DescendantNodesAndSelf())
        {
            switch (node)
            {
                case AssignmentExpressionSyntax:
                case PrefixUnaryExpressionSyntax p when p.IsKind(SyntaxKind.PreIncrementExpression) || p.IsKind(SyntaxKind.PreDecrementExpression):
                case PostfixUnaryExpressionSyntax q when q.IsKind(SyntaxKind.PostIncrementExpression) || q.IsKind(SyntaxKind.PostDecrementExpression):
                    return true;
                case InvocationExpressionSyntax call when model.GetSymbolInfo(call, ct) is { Symbol: null } unbound && RequestCandidate(unbound) is not null:
                    return true;
                case IdentifierNameSyntax id:
                    if (IsClientSymbol(model.GetSymbolInfo(id, ct).Symbol)) return true;
                    break;
                case BaseObjectCreationExpressionSyntax creation when IsType(model.GetTypeInfo(creation, ct).Type, "Hyper.CssStyle"):
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The Call, Submit, Listen, Get, Post, Put or Delete method that an invocation names when it doesn't bind. Such a call is still a
    /// request: reporting it keeps a failed binding from passing as a server value.
    /// </summary>
    private static IMethodSymbol? RequestCandidate(SymbolInfo info, int arguments = 0) =>
        info.CandidateSymbols.OfType<IMethodSymbol>().Where(m => IsUrlRequest(m) || IsRouteRequest(m))
            .OrderByDescending(IsRouteRequest).ThenBy(m => m.Parameters.Length >= arguments ? m.Parameters.Length : int.MaxValue).FirstOrDefault();

    /// <summary>Whether a type is an <c>IRoute</c>, or a record marked <c>[Route]</c> that the route generator hasn't completed yet.</summary>
    private static bool IsRouteType(ITypeSymbol? type) =>
        type is not null && (IsType(type, "Hyper.IRoute")
            || type.AllInterfaces.Any(i => IsType(i, "Hyper.IRoute"))
            || type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Hyper.RouteAttribute"));

    private bool IsClientSymbol(ISymbol? symbol) => symbol switch
    {
        IParameterSymbol p => parameters.Contains(p),
        IPropertySymbol p when DerivesFrom(p.ContainingType, "Hyper.ClientSignals") && !p.IsStatic => true,
        IPropertySymbol { Name: "Value" } p when IsSignal(p.ContainingType) => true,
        { ContainingType: { } t } when DerivesFrom(t, "Hyper.DomObject") => true,
        { ContainingType: { } t } when IsType(t, "Hyper.Browser") => true,
        IMethodSymbol m when IsUrlRequest(m) || IsRouteRequest(m) || ActionPluginName(m) is not null => true,
        _ => false,
    };

    private string Member(ExpressionSyntax node, ExpressionSyntax? receiver, SimpleNameSyntax name)
    {
        var symbol = model.GetSymbolInfo(node, ct).Symbol;
        switch (symbol)
        {
            case IPropertySymbol { Name: "Value" } p when IsSignal(p.ContainingType) && receiver is not null:
                return ServerValue(receiver, signalRef: true, format: null);
            case IPropertySymbol p when DerivesFrom(p.ContainingType, "Hyper.ClientSignals") && !p.IsStatic:
            {
                return ServerValue(receiver ?? (ExpressionSyntax)SyntaxFactory.IdentifierName("this"), signalRef: true, format: "@signal-property:" + Camel(p.Name));
            }
            case IPropertySymbol { Name: "Now" } p when IsType(p.ContainingType, "Hyper.Browser"):
                return "Date.now()";
            case IPropertySymbol { Name: "Length" } p when p.ContainingType.SpecialType == SpecialType.System_String && receiver is not null:
                return Expression(receiver) + ".length";
            case IPropertySymbol or IFieldSymbol when symbol.ContainingType is { } t && DerivesFrom(t, "Hyper.DomObject") && receiver is not null:
                return Expression(receiver) + "." + Camel(name.Identifier.Text);
            default:
                return Fail(node, "can't be translated. Only signals, DOM objects and server values can be read in a translated lambda.");
        }
    }

    private string ConditionalAccess(ConditionalAccessExpressionSyntax conditional) =>
        Bound(conditional.WhenNotNull, Expression(conditional.Expression) + "?");

    /// <summary>The part after <c>?.</c>, whose innermost member binds to <paramref name="receiver"/>.</summary>
    private string Bound(ExpressionSyntax e, string receiver)
    {
        static string Join(string left, string right) => left.EndsWith("?") && !right.StartsWith(".") ? left + "." + right : left + right;
        var symbol = model.GetSymbolInfo(e, ct).Symbol;
        var dom = symbol?.ContainingType is { } t && DerivesFrom(t, "Hyper.DomObject");
        switch (e)
        {
            case MemberBindingExpressionSyntax binding when dom:
                return Join(receiver, "." + Camel(binding.Name.Identifier.Text));
            case ElementBindingExpressionSyntax element when element.ArgumentList.Arguments.Count == 1:
                return Join(receiver, "[" + Unwrap(Expression(element.ArgumentList.Arguments[0].Expression)) + "]");
            case MemberAccessExpressionSyntax member when dom:
                return Bound(member.Expression, receiver) + "." + Camel(member.Name.Identifier.Text);
            case ElementAccessExpressionSyntax element when dom && element.ArgumentList.Arguments.Count == 1:
                return Bound(element.Expression, receiver) + "[" + Unwrap(Expression(element.ArgumentList.Arguments[0].Expression)) + "]";
            case InvocationExpressionSyntax invocation when dom:
                return Bound(invocation.Expression, receiver) + "(" + string.Join(", ", invocation.ArgumentList.Arguments.Select(a => Unwrap(Expression(a.Expression)))) + ")";
            case ConditionalAccessExpressionSyntax inner:
                return Bound(inner.WhenNotNull, Bound(inner.Expression, receiver) + "?");
            default:
                return Fail(e, "can't follow ?. in a translated lambda. Only members of DOM objects can.");
        }
    }

    private string Element(ElementAccessExpressionSyntax element, string receiver)
    {
        var symbol = model.GetSymbolInfo(element, ct).Symbol;
        if (symbol is not IPropertySymbol { IsIndexer: true } p || !DerivesFrom(p.ContainingType, "Hyper.DomObject") || element.ArgumentList.Arguments.Count != 1)
            return Fail(element, "can't be translated. Only DOM objects can be indexed.");
        return receiver + "[" + Unwrap(Expression(element.ArgumentList.Arguments[0].Expression)) + "]";
    }

    private string Invocation(InvocationExpressionSyntax invocation, string? receiverCode)
    {
        var info = model.GetSymbolInfo(invocation, ct);
        if (info.Symbol is null && RequestCandidate(info, invocation.ArgumentList.Arguments.Count) is { } candidate)
        {
            // The route generator runs beside this one, so a [Route] record has no IRoute in this compilation and Call(route)
            // doesn't bind. The generated code in the final compilation does.
            var name = candidate.Name;
            var count = invocation.ArgumentList.Arguments.Count;
            if (IsRouteRequest(candidate) && count >= 1 && count <= candidate.Parameters.Length)
            {
                var type = RequestTarget(invocation, candidate) is { } route ? model.GetTypeInfo(route, ct).Type : null;
                if (IsRouteType(type)) return Request(invocation, candidate);
                return Fail(invocation, $"calls {name} with {(type is null or { TypeKind: TypeKind.Error } ? "an argument whose type can't be found" : $"'{type.ToDisplayString()}'")}, which is not an IRoute or a record marked [Route].");
            }
            return Fail(invocation, $"calls {name} with arguments that don't match any overload.");
        }
        if (info.Symbol is not IMethodSymbol method)
            return Fail(invocation, "doesn't resolve to a method.");
        var args = invocation.ArgumentList.Arguments;
        var receiver = invocation.Expression switch
        {
            MemberAccessExpressionSyntax m when !method.IsStatic || method.IsExtensionMethod => m.Expression,
            _ => null,
        };
        string Receiver() => receiverCode ?? (receiver is null ? Fail(invocation, "needs an object to call the method on.") : Expression(receiver));
        string Args() => string.Join(", ", args.Select(a => Unwrap(Expression(a.Expression))));

        if (IsRouteRequest(method) || IsUrlRequest(method)) return Request(invocation, method);

        if (ActionPluginName(method) is { } action)
            return $"@{action}({string.Join(", ", args.Select(PluginArgument))})";

        if (IsType(method.ContainingType, "Hyper.Browser") && method.Name == "Open")
            return $"window.open({string.Join(", ", args.Select(a => Unwrap(Expression(a.Expression))).Concat(args.Count == 1 ? ["\"_self\""] : []))})";

        if (DerivesFrom(method.ContainingType, "Hyper.DomObject"))
            return $"{Receiver()}.{Camel(method.Name)}({Args()})";

        var containing = method.ContainingType.ToDisplayString();
        if (containing == "System.Math" && MathName(method.Name) is { } math)
        {
            if (method.Name == "Round")
                return Fail(invocation, "uses Math.Round, whose midpoint rules differ from JavaScript Math.round.");
            if (method.Parameters.Length != args.Count)
                return Fail(invocation, "uses a Math overload that can't be translated.");
            return $"Math.{math}({Args()})";
        }

        if (containing == "Hyper.Css")
        {
            // Each argument keeps its parentheses, because string concatenation would otherwise join the digits of
            // an argument such as x + dx instead of adding them.
            var a = args.Select(x => Expression(x.Expression)).ToArray();
            return method.Name switch
            {
                "Translate" when a.Length == 2 => $"('translate(' + {a[0]} + 'px, ' + {a[1]} + 'px)')",
                "Scale" when a.Length == 1 => $"('scale(' + {a[0]} + ')')",
                "Px" when a.Length == 1 => $"({a[0]} + 'px')",
                _ => Fail(invocation, "isn't a supported CSS function."),
            };
        }

        if (method.ContainingType.SpecialType == SpecialType.System_String && method.Name == "IsNullOrEmpty" && args.Count == 1)
            return $"(!{Expression(args[0].Expression)})";

        if (method.ContainingType.SpecialType == SpecialType.System_String && StringMethod(method.Name) is { } stringMethod)
        {
            if (method.Parameters.Length != args.Count || method.Parameters.Any(p => p.Type.ToDisplayString() == "System.StringComparison"))
                return Fail(invocation, "uses a string overload that can't be translated with matching comparison rules.");
            return $"{Receiver()}.{stringMethod}({Args()})";
        }

        if (method.Name == "ToString" && args.Count == 0)
            return $"String({Receiver()})";

        return Fail(invocation, "can't be translated. Translated lambdas can call DOM methods, Math, CSS helpers, HTTP actions and declared action plugins.");
    }

    /// <summary>An argument of an action plugin. A signals group goes in as its name, so the plugin can find it.</summary>
    private string PluginArgument(ArgumentSyntax argument)
    {
        var type = model.GetTypeInfo(argument.Expression, ct).Type;
        if (type is not null && DerivesFrom(type, "Hyper.ClientSignals") && !IsClient(argument.Expression))
            return ServerValue(argument.Expression, signalRef: false, format: "@signal-group-name");
        return Unwrap(Expression(argument.Expression));
    }

    private string Binary(BinaryExpressionSyntax binary)
    {
        var left = Expression(binary.Left);
        var right = Expression(binary.Right);
        var isNull = binary.Left.IsKind(SyntaxKind.NullLiteralExpression) || binary.Right.IsKind(SyntaxKind.NullLiteralExpression);
        switch (binary.Kind())
        {
            case SyntaxKind.EqualsExpression: return $"({left} {(isNull ? "==" : "===")} {right})";
            case SyntaxKind.NotEqualsExpression: return $"({left} {(isNull ? "!=" : "!==")} {right})";
            case SyntaxKind.DivideExpression when IsIntegral(binary.Left) && IsIntegral(binary.Right):
                return $"Math.trunc({left} / {right})";
            // JavaScript runs bitwise operators on 32-bit signed integers, so only an int agrees with C#. A long, a uint
            // or a bool would give another answer in the browser.
            case SyntaxKind.BitwiseAndExpression or SyntaxKind.BitwiseOrExpression or SyntaxKind.ExclusiveOrExpression
                or SyntaxKind.LeftShiftExpression or SyntaxKind.RightShiftExpression:
                return IsInt32Like(binary.Left) && IsInt32Like(binary.Right)
                    ? $"({left} {binary.OperatorToken.Text} {right})"
                    : Fail(binary, "uses a bitwise operator on something other than int. A long, a uint or a bool gives another result in the browser.");
            case SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression
                or SyntaxKind.ModuloExpression or SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression
                or SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression or SyntaxKind.GreaterThanExpression
                or SyntaxKind.GreaterThanOrEqualExpression or SyntaxKind.CoalesceExpression:
                return $"({left} {binary.OperatorToken.Text} {right})";
            default:
                return Fail(binary, "uses an operator that translated lambdas don't support.");
        }
    }

    private string Prefix(PrefixUnaryExpressionSyntax prefix) => prefix.Kind() switch
    {
        SyntaxKind.LogicalNotExpression => $"(!{Expression(prefix.Operand)})",
        SyntaxKind.UnaryMinusExpression => $"(-{Expression(prefix.Operand)})",
        SyntaxKind.UnaryPlusExpression => Expression(prefix.Operand),
        SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression => $"({prefix.OperatorToken.Text}{SignalTarget(prefix.Operand)})",
        _ => Fail(prefix, "uses an operator that translated lambdas don't support."),
    };

    private string Assignment(AssignmentExpressionSyntax assignment)
    {
        var target = SignalTarget(assignment.Left);
        var op = assignment.Kind() switch
        {
            SyntaxKind.SimpleAssignmentExpression => "=",
            SyntaxKind.AddAssignmentExpression => "+=",
            SyntaxKind.SubtractAssignmentExpression => "-=",
            SyntaxKind.MultiplyAssignmentExpression => "*=",
            SyntaxKind.DivideAssignmentExpression => "/=",
            SyntaxKind.CoalesceAssignmentExpression => "??=",
            _ => null,
        };
        if (op is null) return Fail(assignment, "uses an assignment that translated lambdas don't support.");
        if (assignment.IsKind(SyntaxKind.DivideAssignmentExpression) && IsIntegral(assignment.Left) && IsIntegral(assignment.Right))
            return $"({target} = Math.trunc({SignalTarget(assignment.Left)} / {Unwrap(Expression(assignment.Right))}))";
        if (assignment.IsKind(SyntaxKind.DivideAssignmentExpression) && IsIntegral(assignment.Left))
            return Fail(assignment, "uses integer division assignment with a non-integral right-hand value.");
        return $"({target} {op} {Unwrap(Expression(assignment.Right))})";
    }

    /// <summary>The left side of an assignment, which must be a signal.</summary>
    private string SignalTarget(ExpressionSyntax target)
    {
        var symbol = model.GetSymbolInfo(target, ct).Symbol;
        var isSignal = symbol is IPropertySymbol p
            && ((DerivesFrom(p.ContainingType, "Hyper.ClientSignals") && !p.IsStatic) || (p.Name == "Value" && IsSignal(p.ContainingType)));
        return isSignal ? Expression(target) : Fail(target, "can't be assigned. A translated lambda can only assign signals.");
    }

    private string Interpolated(InterpolatedStringExpressionSyntax interpolated)
    {
        var pieces = new List<string>();
        foreach (var content in interpolated.Contents)
        {
            switch (content)
            {
                case InterpolatedStringTextSyntax text:
                    pieces.Add(JsString(text.TextToken.ValueText));
                    break;
                case InterpolationSyntax { AlignmentClause: not null } hole:
                    pieces.Add(Fail(hole, "has an alignment, which translated lambdas don't support."));
                    break;
                case InterpolationSyntax hole:
                    var format = hole.FormatClause?.FormatStringToken.ValueText;
                    if (!IsClient(hole.Expression))
                        pieces.Add(ServerValue(hole.Expression, signalRef: false, format));
                    else if (format is null)
                        pieces.Add(Expression(hole.Expression));
                    else if (System.Text.RegularExpressions.Regex.Match(format, @"^[Ff](\d)$") is { Success: true } fixedPoint)
                        pieces.Add($"{Expression(hole.Expression)}.toFixed({fixedPoint.Groups[1].Value})");
                    else
                        pieces.Add(Fail(hole, "has a format that translated lambdas don't support. Use F0 to F9."));
                    break;
            }
        }
        if (pieces.Count == 0) return "\"\"";
        // A string first makes + concatenate, as C# interpolation does.
        if (interpolated.Contents[0] is not InterpolatedStringTextSyntax) pieces.Insert(0, "\"\"");
        return "(" + string.Join(" + ", pieces) + ")";
    }

    private string CssObject(BaseObjectCreationExpressionSyntax creation)
    {
        if (creation.ArgumentList is { Arguments.Count: > 0 }) return Fail(creation, "can't take constructor arguments.");
        var properties = creation.Initializer?.Expressions.Select(x => x is AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } a
            ? $"{Camel(name.Identifier.Text)}: {Unwrap(Expression(a.Right))}"
            : Fail(x, "isn't a property assignment.")) ?? [];
        return "({" + string.Join(", ", properties) + "})";
    }

    // C# output

    /// <summary>The C# that evaluates a hole: a JSON value, a formatted string or a signal reference.</summary>
    public static string HoleCode(ClientHole hole, string expression, string? route = null) =>
        hole.RouteVerb ? $"global::Hyper.ClientCode.{(hole.Stream ? "StreamRouteVerb" : "RouteVerb")}((global::Hyper.IRoute)({expression}))"
        : hole.RouteUrl ? $"(object)((global::Hyper.IRoute)({expression})).Url"
        : hole.Format is { } special && special.StartsWith("@signal-property:", StringComparison.Ordinal)
            ? $"global::Hyper.ClientCode.SignalPropertyRef({expression}, {CSharpString(special[17..])})"
        : hole.Format == "@route-options-filter" ? $"global::Hyper.ClientCode.RouteOptions((global::Hyper.IRoute)({route}), {expression})"
        : hole.Format is { } url && url.StartsWith("@url-options:", StringComparison.Ordinal)
            ? $"global::Hyper.ClientCode.UrlOptions({CSharpString(url.Substring(13))}, {expression})"
        : hole.Format is "@stream-options" or "@stream-options-reopen"
            ? $"global::Hyper.ClientCode.StreamOptions({(hole.Format == "@stream-options-reopen" ? "true" : "false")}, {expression})"
        : hole.Format == "@route-options" ? $"global::Hyper.ClientCode.RouteOptions((global::Hyper.IRoute)({expression}))"
        : hole.Format == "@route-options-form" ? $"global::Hyper.ClientCode.RouteOptions((global::Hyper.IRoute)({expression}), true)"
        : hole.Format == "@signal-group-name" ? $"(object)global::Hyper.ClientSignals.NameOf({expression})"
        : hole.SignalRef ? $"global::Hyper.ClientCode.SignalRef({expression})"
        : hole.Format is { } format ? $"(object)string.Format(global::System.Globalization.CultureInfo.InvariantCulture, {CSharpString("{0:" + format + "}")}, {expression})"
        : $"(object)({expression})";

    public static string CSharpString(string value) =>
        SymbolDisplay.FormatLiteral(value, quote: true);

    public static string CSharpLiteral(object? value) => value switch
    {
        null => "null",
        string s => CSharpString(s),
        bool b => b ? "true" : "false",
        char c => SymbolDisplay.FormatLiteral(c, quote: true),
        double d => d.ToString("R", CultureInfo.InvariantCulture) + "d",
        float f => f.ToString("R", CultureInfo.InvariantCulture) + "f",
        decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
        long l => l.ToString(CultureInfo.InvariantCulture) + "L",
        IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
        _ => CSharpString(value.ToString() ?? ""),
    };

    // Names and types

    private static string? MathName(string name) => name switch
    {
        "Min" => "min", "Max" => "max", "Abs" => "abs", "Round" => "round", "Floor" => "floor", "Ceiling" => "ceil",
        "Sqrt" => "sqrt", "Pow" => "pow", "Sign" => "sign", "Truncate" => "trunc",
        _ => null,
    };

    private static string? StringMethod(string name) => name switch
    {
        "ToUpper" or "ToUpperInvariant" => "toUpperCase", "ToLower" or "ToLowerInvariant" => "toLowerCase",
        "Trim" => "trim", "Contains" => "includes", "StartsWith" => "startsWith", "EndsWith" => "endsWith",
        _ => null,
    };

    private static string ArgumentName(ArgumentSyntax argument, int position, IMethodSymbol method) =>
        argument.NameColon?.Name.Identifier.ValueText ?? method.Parameters[position].Name;

    /// <summary>The URL or the route of a request, which is the argument for the first parameter.</summary>
    private static ExpressionSyntax? RequestTarget(InvocationExpressionSyntax invocation, IMethodSymbol method) =>
        invocation.ArgumentList.Arguments.Where((argument, i) => ArgumentName(argument, i, method) == method.Parameters[0].Name).FirstOrDefault()?.Expression;

    /// <summary>A request to a URL or a route. The <c>reopen</c> flag of <c>Listen</c> must be a constant.</summary>
    private string Request(InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        var reopen = false;
        var args = invocation.ArgumentList.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            if (ArgumentName(args[i], i, method) != "reopen") continue;
            if (model.GetConstantValue(args[i].Expression, ct) is not { HasValue: true, Value: bool on })
                return Fail(args[i].Expression, "must be true or false, written as a constant.");
            reopen = on;
        }
        // The same text as Widgets.Reopen, Widgets.CloseWithElement and Widgets.NoRetry.
        var stream = reopen ? ", {requestCancellation: 'cleanup', retry: 'always', retryMaxCount: Infinity, retryInterval: 500 + Math.random() * 1000}"
            : ", {requestCancellation: 'cleanup'}";
        var target = RequestTarget(invocation, method)!;
        var filter = args.Where((a, i) => i < method.Parameters.Length && IsType(method.Parameters.FirstOrDefault(p => p.Name == ArgumentName(a, i, method))?.Type, "Hyper.SignalFilter"))
            .FirstOrDefault()?.Expression;
        if (filter is not null && IsClient(filter)) return Fail(filter, "is a signal filter that depends on the browser. A filter is a server value.");
        if (IsRouteRequest(method)) return RouteRequest(target, method.Name, stream, filter, reopen);
        var verb = method.Name is "Listen" or "Get" ? "get" : method.Name.ToLowerInvariant();
        var options = method.Name == "Listen" ? stream
            : filter is not null ? ServerValue(filter, signalRef: false, format: "@url-options:" + verb)
            // The same text as Widgets.RouteOptionsText gives without a filter.
            : verb == "get" ? ", {filterSignals: {include: /(?!)/}}"
            : ", {retry: 'never', retryMaxCount: 0, filterSignals: {include: /(?!)/}}";
        return $"@{verb}({Unwrap(Expression(target))}{options})";
    }

    /// <summary><c>Widgets.Get</c>, <c>Post</c>, <c>Put</c>, <c>Delete</c> or <c>Listen</c> with a URL.</summary>
    private static bool IsUrlRequest(IMethodSymbol method) =>
        IsType(method.ContainingType, "Hyper.Widgets") && method.Name is "Get" or "Post" or "Put" or "Delete" or "Listen"
        && method.Parameters.Length >= 1 && method.Parameters[0].Type.SpecialType == SpecialType.System_String;

    /// <summary><c>Widgets.Call</c>, <c>Submit</c> or <c>Listen</c> with a route.</summary>
    private static bool IsRouteRequest(IMethodSymbol method) =>
        IsType(method.ContainingType, "Hyper.Widgets") && method.Name is "Call" or "Submit" or "Listen"
        && method.Parameters.Length >= 1 && IsType(method.Parameters[0].Type, "Hyper.IRoute");

    /// <summary>
    /// A route request. The route is a server value, so the verb and the URL are both holes. The verb hole is checked
    /// against the five known verbs at run time, so a route can't put other text into the action name.
    /// </summary>
    private string RouteRequest(ExpressionSyntax route, string method, string streamOptions, ExpressionSyntax? filter, bool reopen)
    {
        if (IsClient(route)) return Fail(route, "is a route that depends on the browser. A route is a server value.");
        var stream = method == "Listen";
        var verb = ServerValue(route, signalRef: false, format: null, routeVerb: true, stream: stream);
        var url = ServerValue(route, signalRef: false, format: null, routeUrl: true);
        var options = filter is not null
                ? stream ? ServerValue(filter, signalRef: false, format: reopen ? "@stream-options-reopen" : "@stream-options")
                    : ServerValue(filter, signalRef: false, format: "@route-options-filter", route: route)
            : stream ? streamOptions
            : ServerValue(route, signalRef: false, format: method == "Submit" ? "@route-options-form" : "@route-options");
        return $"@{verb}({url}{options})";
    }

    public static string? ActionPluginName(IMethodSymbol method) =>
        (method.PartialDefinitionPart ?? method.OriginalDefinition).GetAttributes()
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Hyper.DatastarActionAttribute")?
            .ConstructorArguments.FirstOrDefault().Value as string;

    private bool IsInt32Like(ExpressionSyntax e) => model.GetTypeInfo(e, ct).Type?.SpecialType is
        SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
        or SpecialType.System_Int32;

    private bool IsIntegral(ExpressionSyntax e) => model.GetTypeInfo(e, ct).Type?.SpecialType is
        SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
        or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
        or SpecialType.System_Char;

    /// <summary>
    /// A cast keeps the value unchanged in JavaScript when the conversion is implicit, such as int to double or a
    /// type to its base. A narrowing cast, such as double to int, truncates in C# and does nothing in JavaScript.
    /// A char is a one-character string in JavaScript, so a cast from char to a number would give the wrong value.
    /// </summary>
    private bool PreservesValue(CastExpressionSyntax cast)
    {
        var from = model.GetTypeInfo(cast.Expression, ct).Type;
        var to = model.GetTypeInfo(cast, ct).Type;
        if (from is null || to is null) return false;
        if (SymbolEqualityComparer.Default.Equals(from, to)) return true;
        if (from.SpecialType == SpecialType.System_Char) return false;
        return model.Compilation.ClassifyConversion(from, to) is { IsImplicit: true, IsUserDefined: false };
    }

    private static bool IsSignal(INamedTypeSymbol? type) =>
        type is { Name: "Signal", Arity: 1 } && type.ContainingNamespace.ToDisplayString() == "Hyper";

    private static bool IsType(ITypeSymbol? type, string name) => type?.ToDisplayString() == name;

    public static bool DerivesFrom(ITypeSymbol? type, string name)
    {
        for (var t = type; t is not null; t = t.BaseType)
            if (t.ToDisplayString() == name) return true;
        return false;
    }

    public static string Camel(string name) =>
        name.Length == 0 || char.IsLower(name[0]) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

    private sealed class ImmutableParameters(IParameterSymbol?[] symbols)
    {
        public static ImmutableParameters Empty { get; } = new([]);
        public IParameterSymbol?[] Symbols { get; } = symbols;
        public bool Contains(IParameterSymbol p) => Symbols.Any(s => SymbolEqualityComparer.Default.Equals(s, p));
    }
}
