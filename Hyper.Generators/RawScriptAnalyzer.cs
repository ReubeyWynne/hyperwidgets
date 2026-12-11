using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Hyper.Generators;

/// <summary>
/// Warns when <c>Js(string)</c> or <c>Patch.Script(string)</c> receives code that the compiler can't see as a
/// constant. An interpolated string or a variable can carry user text into the browser as script. A lambda passed to
/// <c>Js</c> avoids the risk, because the generator writes server values into it as JSON literals.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawScriptAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "HW0004";

    private static readonly DiagnosticDescriptor NotConstant = new(
        id: DiagnosticId,
        title: "Raw script code isn't a constant",
        messageFormat: "'{0}' receives code that isn't a constant string, so data in it could become script. Pass a lambda to Js, or write the data as a JSON literal and suppress this warning.",
        category: "Hyper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Interpolated strings and other values that change at run time can carry untrusted text into a Datastar expression or a patch script.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [NotConstant];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var widgets = start.Compilation.GetTypeByMetadataName("Hyper.Widgets");
            var patch = start.Compilation.GetTypeByMetadataName("Hyper.Patch");
            if (widgets is null && patch is null) return;

            start.RegisterOperationAction(ctx => Check(ctx, widgets, patch), OperationKind.Invocation);
        });
    }

    private static void Check(OperationAnalysisContext context, INamedTypeSymbol? widgets, INamedTypeSymbol? patch)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var owner = method.ContainingType;
        var isJs = method.Name == "Js" && SymbolEqualityComparer.Default.Equals(owner, widgets);
        var isScript = method.Name == "Script" && SymbolEqualityComparer.Default.Equals(owner, patch);
        if (!isJs && !isScript) return;
        if (invocation.Arguments.Length == 0 || invocation.Arguments[0].Parameter?.Type.SpecialType != SpecialType.System_String) return;

        var value = invocation.Arguments[0].Value;
        if (value.ConstantValue.HasValue) return;
        context.ReportDiagnostic(Diagnostic.Create(NotConstant, value.Syntax.GetLocation(), $"{owner.Name}.{method.Name}"));
    }
}
