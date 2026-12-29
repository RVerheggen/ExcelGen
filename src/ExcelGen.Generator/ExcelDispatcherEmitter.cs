using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace ExcelGen.Generator;

internal static class ExcelDispatcherEmitter
{
    // Excel does not accept longer names.
    private const int MaximumSheetNameLength = 31;

    public static string Emit(
        IReadOnlyList<ExcelTypeName> types,
        bool supportsNullable,
        bool seesOtherExtensions,
        bool supportsAsync)
    {
        // Every method exists once for each kind of list.
        string[] lists = supportsAsync ? ["IEnumerable", "IAsyncEnumerable"] : ["IEnumerable"];

        // Users only see what is in the first namespace.
        var extensions = NamespaceDeclaration(ParseName("ExcelGen"))
            .AddMembers(CreateExtensionsClass(seesOtherExtensions, lists))
            .AddMembers(types.Select(type => CreateConvenienceClass(type, supportsNullable ? "?" : string.Empty, lists)).ToArray());

        return CompilationUnit()
            .AddUsings(
                UsingDirective(ParseName("System")),
                UsingDirective(ParseName("System.Collections.Generic")))
            .AddMembers(
                extensions,
                NamespaceDeclaration(ParseName("ExcelGen.Runtime")).AddMembers(CreateMapperClass(types, lists)))
            .ToGeneratedSource(supportsNullable);
    }

    private static ClassDeclarationSyntax CreateMapperClass(IReadOnlyList<ExcelTypeName> types, string[] lists) =>
        GeneratorHelpers.GeneratedClass("ExcelMapper")
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword))
            .AddTypeParameterListParameters(TypeParameter("T"))
            .AddMembers(lists.Select(list => CreateDispatchMethod(types, list)).ToArray());

    // Types without their own mapper use the one of their closest base type, so the most derived types come first.
    private static MethodDeclarationSyntax CreateDispatchMethod(IReadOnlyList<ExcelTypeName> types, string list)
    {
        var statements = types
            .OrderByDescending(static type => type.Depth)
            .Select(type => ParseStatement(
                $"if (typeof({type.FullName}).IsAssignableFrom(typeof(T))) " +
                $"{{ {type.Name}_ExcelMapper.AddSheet(wb, sheetName, ({list}<{type.FullName}>)items); return; }}"))
            .Append(ParseStatement(
                "throw new NotSupportedException($\"No Excel mapper generated for type {typeof(T).FullName}\");"));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "AddSheet")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .AddParameterListParameters(
                GeneratorHelpers.Parameter("wb", "ExcelWorkbook"),
                GeneratorHelpers.Parameter("sheetName", "string"),
                GeneratorHelpers.Parameter("items", $"{list}<T>"))
            .WithBody(Block(statements));
    }

    // Internal because every project using the generator emits this class; public copies would make
    // AddSheet calls ambiguous when one such project references another.
    private static ClassDeclarationSyntax CreateExtensionsClass(bool seesOtherExtensions, string[] lists) =>
        GeneratorHelpers.GeneratedClass("ExcelGenExtensions")
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword))
            .AddMembers(lists.Select(list => CreateGenericAddSheetMethod(seesOtherExtensions, list)).ToArray());

    // When a referenced project shares its internals, its method is visible too. The compiler prefers a normal
    // parameter over an "in" parameter, so leaving out "in" makes this project's own method win.
    private static MethodDeclarationSyntax CreateGenericAddSheetMethod(bool seesOtherExtensions, string list) =>
        MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "AddSheet")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .AddTypeParameterListParameters(TypeParameter("T"))
            .AddParameterListParameters(
                Parameter(Identifier("wb"))
                    .WithType(ParseTypeName("ExcelWorkbook"))
                    .AddModifiers(Token(SyntaxKind.ThisKeyword)),
                GeneratorHelpers.Parameter("sheetName", "string")
                    .WithModifiers(seesOtherExtensions ? TokenList() : TokenList(Token(SyntaxKind.InKeyword))),
                GeneratorHelpers.Parameter("items", $"{list}<T>"))
            .WithBody(Block(ParseStatement("Runtime.ExcelMapper<T>.AddSheet(wb, sheetName, items);")));

    private static ClassDeclarationSyntax CreateConvenienceClass(ExcelTypeName type, string nullable, string[] lists) =>
        GeneratorHelpers.GeneratedClass($"{type.Name}_ExcelConvenience")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .AddMembers(lists
                .SelectMany(list => new[] { CreateTypedAddSheetMethod(type, list), CreateToExcelMethod(type, nullable, list) })
                .ToArray());

    // Preferred over the generic overload by overload resolution, and usable from referencing projects.
    private static MethodDeclarationSyntax CreateTypedAddSheetMethod(ExcelTypeName type, string list) =>
        MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "AddSheet")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("wb"))
                    .WithType(ParseTypeName("ExcelWorkbook"))
                    .AddModifiers(Token(SyntaxKind.ThisKeyword)),
                GeneratorHelpers.Parameter("sheetName", "string"),
                GeneratorHelpers.Parameter("items", $"{list}<{type.FullName}>"))
            .WithBody(Block(ParseStatement($"Runtime.{type.Name}_ExcelMapper.AddSheet(wb, sheetName, items);")));

    public static string GetDefaultSheetName(ExcelTypeName type) =>
        type.Name.Substring(0, Math.Min(type.Name.Length, MaximumSheetNameLength));

    private static MethodDeclarationSyntax CreateToExcelMethod(ExcelTypeName type, string nullable, string list)
    {
        var fullTypeName = type.FullName;
        return MethodDeclaration(ParseTypeName("ExcelWorkbook"), "ToExcel")
            .AddModifiers(Token(SyntaxKind.PublicKeyword), Token(SyntaxKind.StaticKeyword))
            .AddParameterListParameters(
                Parameter(Identifier("items"))
                    .WithType(ParseTypeName($"{list}<{fullTypeName}>"))
                    .AddModifiers(Token(SyntaxKind.ThisKeyword)),
                Parameter(Identifier("sheetName"))
                    .WithType(ParseTypeName($"string{nullable}"))
                    .WithDefault(EqualsValueClause(LiteralExpression(SyntaxKind.NullLiteralExpression))))
            .WithBody(Block(
                ParseStatement("var wb = new ExcelWorkbook();"),
                ParseStatement($"Runtime.{type.Name}_ExcelMapper.AddSheet(wb, sheetName ?? \"{GetDefaultSheetName(type)}\", items);"),
                ParseStatement("return wb;")));
    }
}
