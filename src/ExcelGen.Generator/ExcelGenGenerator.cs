using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExcelGen.Generator.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator;

[Generator]
public sealed class ExcelGenGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(GeneratorNames.ExcelClassAttribute, IsCandidate, CreateCandidate)
            .Where(static candidate => candidate is not null)
            .Select(static (candidate, _) => candidate!);

        // Generated names only contain the simple type name, so equal names would collide. Names of generated
        // files ignore case.
        var duplicateNames = candidates
            .Select(static (candidate, _) => candidate.Type.Name)
            .Collect()
            .Select(static (names, _) => new EquatableArray<string>(names
                .GroupBy(static name => name, StringComparer.OrdinalIgnoreCase)
                .Where(static group => group.Skip(1).Any())
                .Select(static group => group.Key)));

        // Models are separated from locations and diagnostics, which change whenever text moves in a file.
        var models = candidates
            .Select(static (candidate, _) => candidate.Model)
            .Combine(duplicateNames)
            .Where(static pair => pair.Left != null && !pair.Right.Contains(pair.Left.Type.Name, StringComparer.OrdinalIgnoreCase))
            .Select(static (pair, _) => pair.Left!);

        var dispatcherTypes = models
            .Select(static (model, _) => model.Type)
            .Collect()
            .Select(static (types, _) => new EquatableArray<ExcelTypeName>(types));

        // Projects for .NET Framework use C# 7.3 by default, which has no nullable reference types.
        var supportsNullable = context.ParseOptionsProvider
            .Select(static (options, _) => options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 });

        var supportsAsync = context.CompilationProvider.Select(static (compilation, _) => SupportsAsyncRows(compilation));

        context.RegisterSourceOutput(models.Combine(supportsNullable).Combine(supportsAsync), static (output, input) =>
        {
            var ((model, supportsNullable), supportsAsync) = input;
            output.AddSource(
                $"{model.Type.Name}_ExcelMapper.g.cs",
                ExcelMapperEmitter.Emit(model, supportsNullable, supportsAsync));
        });

        var seesOtherExtensions = context.CompilationProvider
            .Select(static (compilation, _) => SeesExtensionsOfAnotherProject(compilation));

        context.RegisterSourceOutput(
            dispatcherTypes.Combine(supportsNullable).Combine(seesOtherExtensions).Combine(supportsAsync),
            static (output, input) =>
            {
                var (((types, supportsNullable), seesOtherExtensions), supportsAsync) = input;
                if (types.Count > 0)
                {
                    output.AddSource(
                        "ExcelGen_Dispatcher.g.cs",
                        ExcelDispatcherEmitter.Emit(types, supportsNullable, seesOtherExtensions, supportsAsync));
                }
            });

        RegisterDiagnostics(context, candidates, duplicateNames);
    }

    // Only the .NET 8 build of ExcelGen can read rows asynchronously.
    private static bool SupportsAsyncRows(Compilation compilation) =>
        compilation.GetTypeByMetadataName(GeneratorNames.Runtime)?.GetMembers(GeneratorNames.AddAsyncSheetMethod).Length > 0;

    // True when a referenced project uses ExcelGen and shares its internals with this one.
    private static bool SeesExtensionsOfAnotherProject(Compilation compilation) =>
        compilation.SourceModule.ReferencedAssemblySymbols.Any(assembly =>
            assembly.GetTypeByMetadataName(GeneratorNames.GeneratedExtensions) != null &&
            assembly.GivesAccessTo(compilation.Assembly));

    private static void RegisterDiagnostics(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<ExcelCandidate> candidates,
        IncrementalValueProvider<EquatableArray<string>> duplicateNames)
    {
        context.RegisterSourceOutput(
            candidates.SelectMany(static (candidate, _) => candidate.Diagnostics),
            static (output, diagnostic) => output.ReportDiagnostic(diagnostic.ToDiagnostic()));

        context.RegisterSourceOutput(
            context.CompilationProvider
                .Select(static (compilation, _) => ExcelGenValidator.ValidateDefaults(compilation.Assembly))
                .SelectMany(static (diagnostics, _) => diagnostics),
            static (output, diagnostic) => output.ReportDiagnostic(diagnostic.ToDiagnostic()));

        var duplicates = candidates
            .Select(static (candidate, _) => (candidate.Type, candidate.Location))
            .Combine(duplicateNames)
            .Where(static pair => pair.Right.Contains(pair.Left.Type.Name, StringComparer.OrdinalIgnoreCase));

        context.RegisterSourceOutput(duplicates, static (output, pair) => output.ReportDiagnostic(Diagnostic.Create(
            ExcelGenDiagnostics.DuplicateGeneratedTypeName,
            pair.Left.Location,
            pair.Left.Type.DisplayName,
            pair.Left.Type.Name)));
    }

    private static bool IsCandidate(SyntaxNode node, CancellationToken cancellationToken) =>
        node.IsKind(SyntaxKind.ClassDeclaration) || node.IsKind(SyntaxKind.RecordDeclaration);

    private static ExcelCandidate? CreateCandidate(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        // Repeating the attribute on several parts of a partial class is a compiler error; analyze the type once.
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var attribute = type.GetAttributes().First(ExcelTypeMetadata.IsExcelClassAttribute);
        if (!Equals(attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken),
                context.Attributes[0].ApplicationSyntaxReference?.GetSyntax(cancellationToken)))
            return null;

        var diagnostics = new List<DiagnosticInfo>();
        var isValid = ExcelGenValidator.Validate(type, diagnostics);
        cancellationToken.ThrowIfCancellationRequested();

        return new ExcelCandidate(
            ExcelTypeName.Create(type),
            type.Locations.FirstOrDefault(),
            isValid ? ExcelModel.Create(type) : null,
            new EquatableArray<DiagnosticInfo>(diagnostics));
    }
}
