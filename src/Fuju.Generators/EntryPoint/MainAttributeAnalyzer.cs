using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>Reports <c>[Main]</c> classes the entry-point generator cannot use (FUJU0010–FUJU0016).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MainAttributeAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [
        Descriptors.MainShape,
        Descriptors.MainDuplicate,
        Descriptors.MainPlatformMissing,
        Descriptors.MainPlatformUnknown,
        Descriptors.MainPlatformIncomplete,
        Descriptors.MainNotExecutable,
        Descriptors.MainPlatformConstructor,
        Descriptors.MainPlatformDuplicate,
        Descriptors.MainPlatformInvalid,
    ];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? attribute = start.Compilation.GetTypeByMetadataName(KnownNames.MainAttribute);
            if (attribute is null)
                return;

            var found = new ConcurrentBag<(INamedTypeSymbol Type, Location Location)>();
            start.RegisterSymbolAction(c =>
            {
                var type = (INamedTypeSymbol)c.Symbol;
                foreach (AttributeData data in type.GetAttributes())
                {
                    if (!SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute))
                        continue;
                    Location location = data.ApplicationSyntaxReference?.GetSyntax(c.CancellationToken).GetLocation()
                        ?? type.Locations[0];
                    found.Add((type, location));
                    if (MainShape.Problem(type) is { } problem)
                        c.ReportDiagnostic(Diagnostic.Create(Descriptors.MainShape, type.Locations[0], type.ToDisplayString(), problem));
                }
            }, SymbolKind.NamedType);

            start.RegisterCompilationEndAction(end => Finish(end, found));
        });
    }

    private static void Finish(CompilationAnalysisContext context, ConcurrentBag<(INamedTypeSymbol Type, Location Location)> found)
    {
        if (found.IsEmpty)
            return;

        // Sorted so that the messages do not depend on the order symbols were analysed in.
        var apps = found.OrderBy(static f => f.Type.ToDisplayString(), StringComparer.Ordinal).ToArray();
        for (int i = 1; i < apps.Length; i++)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.MainDuplicate, apps[i].Location, apps[i].Type.ToDisplayString(), apps[0].Type.ToDisplayString()));
        }

        var settings = BuildSettings.From(context.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
        if (!settings.Generate)
            return;

        EntryPointPlan plan = EntryPointPlan.Resolve(context.Compilation, settings);
        (INamedTypeSymbol app, Location location) = apps[0];
        if (plan.Target is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.MainPlatformUnknown, location, plan.Source, PlatformTarget.Ids));
            return;
        }

        PlatformTarget target = plan.Target;
        if (plan.OutputMismatch)
        {
            string output = plan.OutputType.Length > 0 ? plan.OutputType : context.Compilation.Options.OutputKind.ToString();
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.MainNotExecutable, location, app.ToDisplayString(), output, target.DisplayName));
            return;
        }

        switch (plan.Status)
        {
            case PlatformStatus.Missing:
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.MainPlatformMissing, location, target.DisplayName, plan.Source, plan.ResolvedDisplayPlatformType, target.Assembly));
                return;
            case PlatformStatus.DuplicateRegistration:
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.MainPlatformDuplicate, location, target.DisplayName, plan.DuplicateFirst!, plan.DuplicateSecond!));
                return;
            case PlatformStatus.InvalidRegistration:
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.MainPlatformInvalid, location, plan.ResolvedDisplayPlatformType, plan.InvalidPlatformName ?? target.DisplayName,
                    plan.InvalidReason!));
                return;
            case PlatformStatus.NoConstructor:
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.MainPlatformConstructor, location, plan.ResolvedDisplayPlatformType));
                return;
        }

        if (!plan.HasRegistration && target.Incomplete is not null)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.MainPlatformIncomplete, location, target.DisplayName, target.Incomplete));
    }
}
