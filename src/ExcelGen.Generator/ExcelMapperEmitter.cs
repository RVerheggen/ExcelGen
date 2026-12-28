using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace ExcelGen.Generator;

internal static class ExcelMapperEmitter
{
    public static string Emit(ExcelModel model, bool supportsNullable, bool supportsAsync)
    {
        var compilationUnit = CompilationUnit()
            .AddUsings(
                GeneratorHelpers.Using("System.Collections.Generic"))
            .AddMembers(
                NamespaceDeclaration(ParseName("ExcelGen.Runtime"))
                    .AddMembers(CreateMapperClass(model, supportsNullable ? "?" : string.Empty, supportsAsync)));

        return compilationUnit.ToGeneratedSource(supportsNullable);
    }

    private static ClassDeclarationSyntax CreateMapperClass(ExcelModel model, string nullable, bool supportsAsync) =>
        GeneratorHelpers.GeneratedClass($"{model.Type.Name}_ExcelMapper")
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword))
            .AddMembers(
                CreateAddSheetMethod(model, isAsync: false),
                CreateStartSheetMethod(model),
                CreateWriteSheetMethod(model),
                CreateWriteHeaderMethod(model),
                CreateWriteRowMethod(model, nullable),
                CreateApplyColumnStylesMethod(model),
                CreateApplyColumnWidthsMethod(model),
                CreateApplyColumnVisibilityMethod(model))
            .AddMembers(supportsAsync ? [CreateAddSheetMethod(model, isAsync: true)] : [])
            .AddMembers(HasTotals(model) ? [CreateWriteTotalsMethod(model)] : [])
            .AddMembers(model.Columns
                .Select(static column => column.Enum)
                .OfType<ExcelEnumModel>()
                .Distinct()
                .Select(model => CreateGetEnumNameMethod(model, nullable))
                .ToArray());

    private static MethodDeclarationSyntax CreateAddSheetMethod(ExcelModel model, bool isAsync)
    {
        var statements = new List<StatementSyntax>();
        if (model.Columns.Any(static column => column.Boolean is { Style: ExcelBooleanStyle.Checkbox }))
            statements.Add(ParseStatement("ExcelGenRuntime.EnableCheckboxes(wb);"));
        statements.Add(ParseStatement(isAsync
            ? $"ExcelGenRuntime.{GeneratorNames.AddAsyncSheetMethod}(wb, sheetName, items, StartSheet, WriteRow, {(HasTotals(model) ? "WriteTotals" : "null")});"
            : "ExcelGenRuntime.AddSheet(wb, sheetName, items, WriteSheet);"));

        return GeneratorHelpers.VoidMethod(
            "AddSheet",
            statements,
            GeneratorHelpers.Parameter("wb", "ExcelWorkbook"),
            GeneratorHelpers.Parameter("sheetName", "string"),
            GeneratorHelpers.Parameter("items", $"{(isAsync ? "IAsyncEnumerable" : "IEnumerable")}<{model.Type.FullName}>"));
    }

    private static MethodDeclarationSyntax CreateStartSheetMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();

        // The runtime writes cells straight to the file format, so all settings must come before the first cell.
        AddFontStatement(model, statements);
        AddWorksheetWrapStatement(model, statements);
        AddHeaderColorStatements(model, statements);
        AddAutoSizeStatement(model, statements);
        AddHeaderRowStatements(model, statements);
        statements.Add(ParseStatement("ApplyColumnStyles(ws);"));
        statements.Add(ParseStatement("ApplyExplicitColumnWidths(ws);"));
        statements.Add(ParseStatement("ApplyColumnVisibility(ws);"));
        statements.Add(ParseStatement("WriteHeader(ws);"));

        return GeneratorHelpers.VoidMethod(
            "StartSheet",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));
    }

    private static MethodDeclarationSyntax CreateWriteSheetMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();
        statements.Add(ParseStatement("StartSheet(ws);"));
        statements.Add(ParseStatement("int row = 2;"));
        statements.Add(ParseStatement(
            "foreach (var it in items) { " +
            "if (it is null) throw new global::System.InvalidOperationException(" +
            "\"Item \" + (row - 1) + \" of the list is null. Remove null items before exporting.\"); " +
            "WriteRow(ws, row++, it); }"));
        if (HasTotals(model))
            statements.Add(ParseStatement("WriteTotals(ws, row);"));

        return GeneratorHelpers.VoidMethod(
            "WriteSheet",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"),
            GeneratorHelpers.Parameter("items", $"IEnumerable<{model.Type.FullName}>"));
    }

    private static bool HasTotals(ExcelModel model) =>
        model.Columns.Any(static column => column.Total != ExcelTotal.None);

    private static MethodDeclarationSyntax CreateWriteTotalsMethod(ExcelModel model)
    {
        var labelColumn = model.Columns
            .Where(static column => column.IsHidden != true)
            .OrderBy(static column => column.ExcelIndex)
            .FirstOrDefault();
        var labelIndex = model.TotalLabel.Length > 0 && labelColumn is { Total: ExcelTotal.None } ? labelColumn.ExcelIndex : 0;
        return GeneratorHelpers.VoidMethod(
            "WriteTotals",
            [ParseStatement($"ExcelGenRuntime.WriteTotals(ws, row, {labelIndex}, {GeneratorHelpers.Literal(model.TotalLabel)});")],
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"),
            GeneratorHelpers.Parameter("row", "int"));
    }

    private static void AddFontStatement(ExcelModel model, ICollection<StatementSyntax> statements)
    {
        if (model.FontSize is not > 0 && string.IsNullOrEmpty(model.FontName))
            return;

        var fontLiteral = GeneratorHelpers.NullableLiteral(model.FontName);
        var sizeLiteral = (model.FontSize ?? 0).ToString(CultureInfo.InvariantCulture);
        statements.Add(ParseStatement($"ExcelGenRuntime.SetDefaultFont(ws, {fontLiteral}, {sizeLiteral});"));
    }

    private static void AddHeaderColorStatements(ExcelModel model, ICollection<StatementSyntax> statements)
    {
        if (model.HeaderTextColor is { } textColor)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetHeaderTextColor(ws, {textColor.R}, {textColor.G}, {textColor.B});"));
        }

        if (model.HeaderColor is not { } color || model.Columns.Count == 0)
            return;

        statements.Add(ParseStatement(
            $"ExcelGenRuntime.SetHeaderBackgroundColor(ws, {color.R}, {color.G}, {color.B}, " +
            $"{model.Columns.Max(static column => column.ExcelIndex)});"));
    }

    private static void AddWorksheetWrapStatement(
        ExcelModel model,
        ICollection<StatementSyntax> statements)
    {
        if (model.WrapText is { } wrapText)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetWorksheetWrapText(ws, {GetBooleanLiteral(wrapText)});"));
        }
    }

    private static void AddHeaderRowStatements(ExcelModel model, ICollection<StatementSyntax> statements)
    {
        if (model.Columns.Count == 0)
            return;

        if (model.FreezeHeader)
            statements.Add(ParseStatement("ExcelGenRuntime.FreezeHeaderRow(ws);"));
        if (model.AutoFilter)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.EnableAutoFilter(ws, {model.Columns.Min(static column => column.ExcelIndex)}, " +
                $"{model.Columns.Max(static column => column.ExcelIndex)});"));
        }
    }

    private static void AddAutoSizeStatement(ExcelModel model, ICollection<StatementSyntax> statements)
    {
        if (model.AutoSizeColumns)
            statements.Add(ParseStatement("ExcelGenRuntime.EnableColumnAutoSize(ws);"));
    }

    private static MethodDeclarationSyntax CreateWriteHeaderMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();
        foreach (var column in model.Columns)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetHeaderCell(ws, 1, {column.ExcelIndex}, " +
                $"{GeneratorHelpers.Literal(column.ColumnName)});"));
        }

        return GeneratorHelpers.VoidMethod(
            "WriteHeader",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));
    }

    private static MethodDeclarationSyntax CreateWriteRowMethod(ExcelModel model, string nullable)
    {
        var statements = new List<StatementSyntax>();
        if (model.RowStyles.Count > 0)
            statements.Add(ParseStatement($"int rowStyle = {GetStyleNumber(model.RowStyles, step: 1)};"));

        foreach (var column in model.Columns)
        {
            if (model.RowStyles.Count + column.Styles.Count > 0)
            {
                var style = (column.Styles.Count, model.RowStyles.Count) switch
                {
                    (0, _) => "rowStyle",
                    (_, 0) => GetStyleNumber(column.Styles, step: 1),
                    _ => $"({GetStyleNumber(column.Styles, model.RowStyles.Count + 1)}) + rowStyle"
                };
                statements.Add(ParseStatement($"ExcelGenRuntime.UseColumnStyle(ws, {column.ExcelIndex}, {style});"));
            }

            // Unsupported types could otherwise convert implicitly to an unintended overload, such as char to long.
            var property = $"item.{GeneratorHelpers.EscapeKeyword(column.PropertyName)}";
            var value = column switch
            {
                { Enum: not null } => $"GetEnumName({property})",
                { IsSupportedType: false } => $"(object{nullable}){property}",
                // Excel keeps 15 digits, but a decimal does not lose any while writing.
                { IsUnsignedLong: true } => $"(decimal{(column.IsNullable ? "?" : string.Empty)}){property}",
                { IsLink: false } => $"{property}?.OriginalString",
                { Boolean: { TrueText: { } trueText, FalseText: { } falseText } } =>
                    ConvertBoolean(column, property, GetCellText(trueText, nullable), GetCellText(falseText, nullable), "null"),
                { Boolean.Style: ExcelBooleanStyle.Number } => ConvertBoolean(column, property, "1L", "0L", "(long?)null"),
                _ => property + GetDateConversion(column)
            };
            var method = column switch
            {
                { DateType: ExcelDateType.TimeOnly } => "SetTimeOfDay",
                { IsLink: true } => "SetLink",
                { Boolean.Style: ExcelBooleanStyle.Checkbox } => "SetCheckbox",
                _ => "SetCellValue"
            };
            statements.Add(ParseStatement($"ExcelGenRuntime.{method}(ws, rowIndex, {column.ExcelIndex}, {value});"));
        }

        if (model.Columns.Any(static column => column.BackgroundColor != null || column.Styles.Any(HasBackground)) ||
            model.RowStyles.Any(HasBackground))
            statements.Add(ParseStatement("ExcelGenRuntime.CompleteRow(ws, rowIndex);"));

        return GeneratorHelpers.VoidMethod(
            "WriteRow",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"),
            GeneratorHelpers.Parameter("rowIndex", "int"),
            GeneratorHelpers.Parameter("item", model.Type.FullName));
    }

    private static string GetStyleNumber(IReadOnlyList<ExcelConditionalStyle> styles, int step) =>
        string.Concat(styles.Select((style, index) =>
            $"item.{GeneratorHelpers.EscapeKeyword(style.Condition)} ? {(index + 1) * step} : ")) + "0";

    // Every combination of a column style and a row style gets a number: that of the column style times the number
    // of row styles plus one, plus that of the row style. Zero is the normal style and does not need to be added.
    private static IEnumerable<ExcelConditionalStyle> GetStyleCombinations(ExcelModel model, ExcelColumnModel column)
    {
        var none = new ExcelConditionalStyle(string.Empty, TextColor: null, BackgroundColor: null, IsBold: false);
        return from columnStyle in column.Styles.Prepend(none)
               from rowStyle in model.RowStyles.Prepend(none)
               where columnStyle != none || rowStyle != none
               select new ExcelConditionalStyle(
                   string.Empty,
                   columnStyle.TextColor ?? rowStyle.TextColor,
                   columnStyle.BackgroundColor ?? rowStyle.BackgroundColor,
                   columnStyle.IsBold || rowStyle.IsBold);
    }

    private static bool HasBackground(ExcelConditionalStyle style) => style.BackgroundColor != null;

    // Reads the property only once, with syntax that C# 7.3 also supports.
    private static string ConvertBoolean(
        ExcelColumnModel column,
        string property,
        string trueValue,
        string falseValue,
        string nullValue) =>
        column.IsNullable
            ? $"{property} is bool value{column.ExcelIndex} ? (value{column.ExcelIndex} ? {trueValue} : {falseValue}) : {nullValue}"
            : $"{property} ? {trueValue} : {falseValue}";

    // Without a text, the cell is left out and stays really empty.
    private static string GetCellText(string text, string nullable) =>
        text.Length == 0 ? $"(string{nullable})null" : GeneratorHelpers.Literal(text);

    // Converting here instead of in the runtime also supports these types on .NET 6 and 7, which use the
    // .NET Standard build. Excel cannot store an offset, so the local date and time are exported.
    private static string GetDateConversion(ExcelColumnModel column)
    {
        var conversion = column.DateType switch
        {
            ExcelDateType.DateTimeOffset => ".DateTime",
            ExcelDateType.DateOnly => ".ToDateTime(global::System.TimeOnly.MinValue)",
            ExcelDateType.TimeOnly => ".ToTimeSpan()",
            _ => string.Empty
        };
        return column.IsNullable && conversion.Length > 0 ? "?" + conversion : conversion;
    }

    private static MethodDeclarationSyntax CreateApplyColumnWidthsMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();
        foreach (var column in model.Columns)
        {
            if (column.Width is { } width)
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.SetColumnWidth(ws, {column.ExcelIndex}, {width});"));
            }
        }

        return GeneratorHelpers.VoidMethod(
            "ApplyExplicitColumnWidths",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));
    }

    private static MethodDeclarationSyntax CreateApplyColumnStylesMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();
        foreach (var column in model.Columns)
        {
            AddColumnFormatStatements(column, statements);

            if (column.TextColor is { } textColor)
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.SetColumnTextColor(ws, {column.ExcelIndex}, {textColor.R}, {textColor.G}, {textColor.B});"));
            }

            if (column.BackgroundColor is { } color)
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.SetColumnBackgroundColor(ws, {column.ExcelIndex}, {color.R}, {color.G}, {color.B});"));
            }

            foreach (var style in GetStyleCombinations(model, column))
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.AddColumnStyle(ws, {column.ExcelIndex}, {GetArgbLiteral(style.TextColor)}, " +
                    $"{GetArgbLiteral(style.BackgroundColor)}, {GetBooleanLiteral(style.IsBold)});"));
            }

            if (column.Total != ExcelTotal.None)
                statements.Add(ParseStatement($"ExcelGenRuntime.SetColumnTotal(ws, {column.ExcelIndex}, ExcelTotal.{column.Total});"));

            AddColumnAlignmentStatements(column, statements);

            if (column.WrapText is { } wrapText)
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.SetColumnWrapText(ws, {column.ExcelIndex}, {GetBooleanLiteral(wrapText)});"));
            }
        }

        return GeneratorHelpers.VoidMethod(
            "ApplyColumnStyles",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));
    }

    private static void AddColumnFormatStatements(
        ExcelColumnModel column,
        ICollection<StatementSyntax> statements)
    {
        if (column.Format is { } format)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetColumnNumberFormat(ws, {column.ExcelIndex}, " +
                $"{GeneratorHelpers.Literal(format)});"));
        }

        if (column.DateFormat != null || column.DateTimeFormat != null)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetColumnDateFormats(ws, {column.ExcelIndex}, " +
                $"{GeneratorHelpers.NullableLiteral(column.DateFormat)}, {GeneratorHelpers.NullableLiteral(column.DateTimeFormat)});"));
        }

        var reserveWidth = column.DateType switch
        {
            ExcelDateType.DateTime or ExcelDateType.DateTimeOffset => $"ReserveDateWidth(ws, {column.ExcelIndex}, false)",
            ExcelDateType.TimeSpan => $"ReserveDateWidth(ws, {column.ExcelIndex}, true)",
            ExcelDateType.DateOnly => $"ReserveDateOnlyWidth(ws, {column.ExcelIndex})",
            ExcelDateType.TimeOnly => $"ReserveTimeOfDayWidth(ws, {column.ExcelIndex})",
            _ => null
        };
        if (reserveWidth != null)
            statements.Add(ParseStatement($"ExcelGenRuntime.{reserveWidth};"));
    }

    private static void AddColumnAlignmentStatements(
        ExcelColumnModel column,
        ICollection<StatementSyntax> statements)
    {
        if (column.HorizontalAlignment is { } horizontal)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetColumnHorizontalAlignment(ws, {column.ExcelIndex}, " +
                $"{GetHorizontalAlignmentExpression(horizontal)});"));
        }

        if (column.VerticalAlignment is { } vertical)
        {
            statements.Add(ParseStatement(
                $"ExcelGenRuntime.SetColumnVerticalAlignment(ws, {column.ExcelIndex}, " +
                $"{GetVerticalAlignmentExpression(vertical)});"));
        }
    }

    private static MethodDeclarationSyntax CreateApplyColumnVisibilityMethod(ExcelModel model)
    {
        var statements = new List<StatementSyntax>();
        foreach (var column in model.Columns)
        {
            if (column.IsHidden is { } isHidden)
            {
                statements.Add(ParseStatement(
                    $"ExcelGenRuntime.SetColumnHidden(ws, {column.ExcelIndex}, " +
                    $"{GetBooleanLiteral(isHidden)});"));
            }
        }

        return GeneratorHelpers.VoidMethod(
            "ApplyColumnVisibility",
            statements,
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));
    }

    // Compares numeric values instead of members, because using an obsolete member would cause a compiler warning.
    // Combined flags, undefined values and ambiguous names fall back to ToString().
    private static MemberDeclarationSyntax CreateGetEnumNameMethod(ExcelEnumModel model, string nullable)
    {
        var cases = string.Concat(model.Members.Select(static member =>
            $"case {member.Value}: return {member.Text};"));

        return ParseMemberDeclaration(
            $"private static string{nullable} GetEnumName({model.FullName}? value) {{ " +
            "if (value == null) return null; " +
            $"switch (({model.UnderlyingType})value.Value) {{ {cases} default: return value.Value.ToString(); }} }}")!;
    }

    private static string GetBooleanLiteral(bool value) => value ? "true" : "false";

    private static string GetArgbLiteral((byte R, byte G, byte B)? color) =>
        color is { } value ? FormattableString.Invariant($"\"FF{value.R:X2}{value.G:X2}{value.B:X2}\"") : "null";

    private static string GetHorizontalAlignmentExpression(int value) => value switch
    {
        0 => "ExcelHorizontalAlignment.General",
        1 => "ExcelHorizontalAlignment.Left",
        2 => "ExcelHorizontalAlignment.Center",
        3 => "ExcelHorizontalAlignment.Right",
        4 => "ExcelHorizontalAlignment.Fill",
        5 => "ExcelHorizontalAlignment.Justify",
        6 => "ExcelHorizontalAlignment.CenterContinuous",
        7 => "ExcelHorizontalAlignment.Distributed",
        _ => throw new InvalidOperationException("Horizontal-alignment value was not validated")
    };

    private static string GetVerticalAlignmentExpression(int value) => value switch
    {
        0 => "ExcelVerticalAlignment.Top",
        1 => "ExcelVerticalAlignment.Center",
        2 => "ExcelVerticalAlignment.Bottom",
        3 => "ExcelVerticalAlignment.Justify",
        4 => "ExcelVerticalAlignment.Distributed",
        _ => throw new InvalidOperationException("Vertical-alignment value was not validated")
    };
}
