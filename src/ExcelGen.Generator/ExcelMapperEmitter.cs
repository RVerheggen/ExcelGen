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
        var source = compilationUnit.ToGeneratedSource(supportsNullable);
        return model.Columns.Count > 0
            ? source + ExcelColumnChoicesEmitter.Emit(model, supportsNullable ? "?" : string.Empty, supportsAsync)
            : source;
    }

    private static ClassDeclarationSyntax CreateMapperClass(ExcelModel model, string nullable, bool supportsAsync) =>
        GeneratorHelpers.GeneratedClass($"{model.Type.Name}_ExcelMapper")
            .AddModifiers(Token(SyntaxKind.InternalKeyword), Token(SyntaxKind.StaticKeyword), Token(SyntaxKind.PartialKeyword))
            .AddMembers(
                CreateAddSheetMethod(model, isAsync: false),
                CreateWorksheetMethod("StartSheet", CreateStartSheetStatements(model, hasChoices: false)),
                CreateWorksheetMethod("WriteSheet", CreateWriteSheetStatements(model, hasChoices: false))
                    .AddParameterListParameters(GeneratorHelpers.Parameter("items", $"IEnumerable<{model.Type.FullName}>")),
                CreateWorksheetMethod("WriteHeader", CreateWriteHeaderStatements(model, hasChoices: false)),
                CreateWorksheetMethod("WriteRow", CreateWriteRowStatements(model, nullable, hasChoices: false))
                    .AddParameterListParameters(
                        GeneratorHelpers.Parameter("rowIndex", "int"),
                        GeneratorHelpers.Parameter("item", model.Type.FullName)),
                CreateWorksheetMethod("ApplyColumnStyles", CreateApplyColumnStylesStatements(model, hasChoices: false)),
                CreateWorksheetMethod("ApplyExplicitColumnWidths", CreateApplyColumnWidthsStatements(model, hasChoices: false)),
                CreateWorksheetMethod("ApplyColumnVisibility", CreateApplyColumnVisibilityStatements(model, hasChoices: false)))
            .AddMembers(supportsAsync ? [CreateAddSheetMethod(model, isAsync: true)] : [])
            .AddMembers(model.HasTotals ? [CreateWriteTotalsMethod(model)] : [])
            .AddMembers(model.Columns
                .Select(static column => column.Enum)
                .OfType<ExcelEnumModel>()
                .Distinct()
                .Select(model => CreateGetEnumNameMethod(model, nullable))
                .ToArray());

    private static MethodDeclarationSyntax CreateWorksheetMethod(string name, IEnumerable<string> statements) =>
        GeneratorHelpers.VoidMethod(name, statements, GeneratorHelpers.Parameter("ws", "ExcelWorksheet"));

    /// <summary>
    /// Creates statements for each column, which get the expression for its position. With choices, that is a
    /// lookup, and the statements only run when the column is not removed. Those exports have their own methods, so
    /// that normal exports do not have to look up anything.
    /// </summary>
    private static List<string> CreateColumnStatements(
        ExcelModel model,
        bool hasChoices,
        Action<ExcelColumnModel, string, ICollection<string>> add)
    {
        var statements = new List<string>();
        for (var position = 0; position < model.Columns.Count; position++)
        {
            var column = model.Columns[position];
            if (!hasChoices)
            {
                add(column, column.ExcelIndex.ToString(CultureInfo.InvariantCulture), statements);
                continue;
            }

            var columnStatements = new List<string>();
            add(column, $"columns[{position}]", columnStatements);
            if (columnStatements.Count > 0)
                statements.Add($"if (columns[{position}] != 0)\r\n{{\r\n    {string.Join("\r\n    ", columnStatements)}\r\n}}");
        }

        return statements;
    }

    private static MethodDeclarationSyntax CreateAddSheetMethod(ExcelModel model, bool isAsync)
    {
        var statements = new List<string>();
        if (model.Columns.Any(static column => column.Boolean is { Style: ExcelBooleanStyle.Checkbox }))
            statements.Add("ExcelGenRuntime.EnableCheckboxes(wb);");
        statements.Add(isAsync
            ? $"ExcelGenRuntime.{GeneratorNames.AddAsyncSheetMethod}(wb, sheetName, items, StartSheet, WriteRow, {(model.HasTotals ? "WriteTotals" : "null")});"
            : "ExcelGenRuntime.AddSheet(wb, sheetName, items, WriteSheet);");

        return GeneratorHelpers.VoidMethod(
            "AddSheet",
            statements,
            GeneratorHelpers.Parameter("wb", "ExcelWorkbook"),
            GeneratorHelpers.Parameter("sheetName", "string"),
            GeneratorHelpers.Parameter("items", $"{(isAsync ? "IAsyncEnumerable" : "IEnumerable")}<{model.Type.FullName}>"));
    }

    public static List<string> CreateStartSheetStatements(ExcelModel model, bool hasChoices)
    {
        var statements = new List<string>();

        // The runtime writes cells straight to the file format, so all settings must come before the first cell.
        AddFontStatement(model, statements);
        AddWorksheetWrapStatement(model, statements);
        AddHeaderColorStatements(model, statements, hasChoices);
        AddAutoSizeStatement(model, statements);
        AddHeaderRowStatements(model, statements, hasChoices);
        statements.Add(hasChoices ? "ApplyColumnStyles(ws, columns);" : "ApplyColumnStyles(ws);");
        statements.Add(hasChoices ? "ApplyExplicitColumnWidths(ws, columns);" : "ApplyExplicitColumnWidths(ws);");
        statements.Add(hasChoices ? "ApplyColumnVisibility(ws, settings, columns);" : "ApplyColumnVisibility(ws);");
        statements.Add(hasChoices ? "WriteHeader(ws, settings, columns);" : "WriteHeader(ws);");

        return statements;
    }

    public static List<string> CreateWriteSheetStatements(ExcelModel model, bool hasChoices)
    {
        var statements = new List<string>();
        statements.Add(hasChoices ? "StartSheet(ws, settings, columns);" : "StartSheet(ws);");
        statements.Add("int row = 2;");
        statements.Add(
            "foreach (var it in items)\r\n{\r\n" +
            "    if (it is null)\r\n        throw new global::System.InvalidOperationException(" +
            "\"Item \" + (row - 1) + \" of the list is null. Remove null items before exporting.\");\r\n" +
            (hasChoices ? "    WriteRow(ws, row++, it, columns);\r\n}" : "    WriteRow(ws, row++, it);\r\n}"));
        if (model.HasTotals)
        {
            statements.Add(hasChoices
                ? $"ExcelGenRuntime.WriteTotals(ws, row, columns, {GeneratorHelpers.Literal(model.TotalLabel)});"
                : "WriteTotals(ws, row);");
        }

        return statements;
    }

    private static MethodDeclarationSyntax CreateWriteTotalsMethod(ExcelModel model)
    {
        var labelColumn = model.Columns
            .Where(static column => column.IsHidden != true)
            .OrderBy(static column => column.ExcelIndex)
            .FirstOrDefault();
        var labelIndex = model.TotalLabel.Length > 0 && labelColumn is { Total: ExcelTotal.None } ? labelColumn.ExcelIndex : 0;
        return GeneratorHelpers.VoidMethod(
            "WriteTotals",
            [$"ExcelGenRuntime.WriteTotals(ws, row, {labelIndex}, {GeneratorHelpers.Literal(model.TotalLabel)});"],
            GeneratorHelpers.Parameter("ws", "ExcelWorksheet"),
            GeneratorHelpers.Parameter("row", "int"));
    }

    private static void AddFontStatement(ExcelModel model, ICollection<string> statements)
    {
        if (model.FontSize is not > 0 && string.IsNullOrEmpty(model.FontName))
            return;

        var fontLiteral = GeneratorHelpers.NullableLiteral(model.FontName);
        var sizeLiteral = (model.FontSize ?? 0).ToString(CultureInfo.InvariantCulture);
        statements.Add($"ExcelGenRuntime.SetDefaultFont(ws, {fontLiteral}, {sizeLiteral});");
    }

    private static void AddHeaderColorStatements(ExcelModel model, ICollection<string> statements, bool hasChoices)
    {
        if (model.HeaderTextColor is { } textColor)
        {
            statements.Add(
                $"ExcelGenRuntime.SetHeaderTextColor(ws, {textColor.R}, {textColor.G}, {textColor.B});");
        }

        if (model.HeaderColor is not { } color || model.Columns.Count == 0)
            return;

        statements.Add(
            $"ExcelGenRuntime.SetHeaderBackgroundColor(ws, {color.R}, {color.G}, {color.B}, " +
            $"{GetLastColumn(model, hasChoices)});");
    }

    private static string GetFirstColumn(ExcelModel model, bool hasChoices) => hasChoices
        ? "ExcelGenRuntime.GetFirstColumn(columns)"
        : model.Columns.Min(static column => column.ExcelIndex).ToString(CultureInfo.InvariantCulture);

    private static string GetLastColumn(ExcelModel model, bool hasChoices) => hasChoices
        ? "ExcelGenRuntime.GetLastColumn(columns)"
        : model.Columns.Max(static column => column.ExcelIndex).ToString(CultureInfo.InvariantCulture);

    private static void AddWorksheetWrapStatement(
        ExcelModel model,
        ICollection<string> statements)
    {
        if (model.WrapText is { } wrapText)
        {
            statements.Add(
                $"ExcelGenRuntime.SetWorksheetWrapText(ws, {GetBooleanLiteral(wrapText)});");
        }
    }

    private static void AddHeaderRowStatements(ExcelModel model, ICollection<string> statements, bool hasChoices)
    {
        if (model.Columns.Count == 0)
            return;

        if (model.FreezeHeader)
            statements.Add("ExcelGenRuntime.FreezeHeaderRow(ws);");
        if (model.AutoFilter)
        {
            statements.Add(
                $"ExcelGenRuntime.EnableAutoFilter(ws, {GetFirstColumn(model, hasChoices)}, {GetLastColumn(model, hasChoices)});");
        }
    }

    private static void AddAutoSizeStatement(ExcelModel model, ICollection<string> statements)
    {
        if (model.AutoSizeColumns)
            statements.Add("ExcelGenRuntime.EnableColumnAutoSize(ws);");
    }

    public static List<string> CreateWriteHeaderStatements(ExcelModel model, bool hasChoices)
    {
        var statements = CreateColumnStatements(model, hasChoices, (column, index, statements) =>
        {
            statements.Add(
                $"ExcelGenRuntime.SetHeaderCell(ws, 1, {index}, " +
                $"{(hasChoices ? $"settings.{GeneratorHelpers.EscapeKeyword(column.PropertyName)}.Header" : GeneratorHelpers.Literal(column.ColumnName))});");
        });

        return statements;
    }

    public static List<string> CreateWriteRowStatements(ExcelModel model, string nullable, bool hasChoices)
    {
        var statements = new List<string>();
        if (model.RowStyles.Count > 0)
            statements.Add($"int rowStyle = {GetStyleNumber(model.RowStyles, step: 1)};");
        AddSharedObjectStatements(model, statements, hasChoices);

        statements.AddRange(CreateColumnStatements(model, hasChoices, (column, index, cells) =>
        {
            if (model.RowStyles.Count + column.Styles.Count > 0)
            {
                var style = (column.Styles.Count, model.RowStyles.Count) switch
                {
                    (0, _) => "rowStyle",
                    (_, 0) => GetStyleNumber(column.Styles, step: 1),
                    _ => $"({GetStyleNumber(column.Styles, model.RowStyles.Count + 1)}) + rowStyle"
                };
                cells.Add($"ExcelGenRuntime.UseColumnStyle(ws, {index}, {style});");
            }

            // Unsupported types could otherwise convert implicitly to an unintended overload, such as char to long.
            var property = GetValueExpression(model, column);
            var value = column switch
            {
                { Enum: not null } => $"GetEnumName({property})",
                { IsSupportedType: false } => $"(object{nullable}){property}",
                // Excel keeps 15 digits, but a decimal does not lose any while writing.
                { IsUnsignedLong: true } => $"(decimal{(CanBeNull(column) ? "?" : string.Empty)}){property}",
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
            cells.Add($"ExcelGenRuntime.{method}(ws, rowIndex, {index}, {value});");
        }));

        if (model.Columns.Any(static column => column.BackgroundColor != null || column.Styles.Any(HasBackground)) ||
            model.RowStyles.Any(HasBackground))
            statements.Add("ExcelGenRuntime.CompleteRow(ws, rowIndex);");

        return statements;
    }

    /// <summary>Reads an object once when several columns use it, unless all of these are removed.</summary>
    private static void AddSharedObjectStatements(ExcelModel model, ICollection<string> statements, bool hasChoices)
    {
        foreach (var group in model.Columns
                     .Select(static (column, position) => (column, position))
                     .Where(static pair => pair.column.Path != null)
                     .GroupBy(static pair => pair.column.Path!.Property, StringComparer.Ordinal)
                     .Where(static group => group.Skip(1).Any()))
        {
            var value = $"item.{GeneratorHelpers.EscapeKeyword(group.Key)}";
            if (hasChoices)
            {
                var isUsed = string.Join(" || ", group.Select(static pair => $"columns[{pair.position}] != 0"));
                value = $"{isUsed} ? {value} : default({group.First().column.Path!.TypeName})";
            }

            statements.Add($"var {GetSharedObjectName(group.First().column)} = {value};");
        }
    }

    private static string GetSharedObjectName(ExcelColumnModel firstColumn) => $"object{firstColumn.ExcelIndex}";

    private static string GetValueExpression(ExcelModel model, ExcelColumnModel column)
    {
        if (column.Path is not { } path)
            return $"item.{GeneratorHelpers.EscapeKeyword(column.PropertyName)}";

        var users = model.Columns.Where(other => string.Equals(other.Path?.Property, path.Property, StringComparison.Ordinal)).ToArray();
        return (users.Length > 1 ? GetSharedObjectName(users[0]) : $"item.{GeneratorHelpers.EscapeKeyword(path.Property)}") + path.Access;
    }

    /// <summary>Whether the value can be null, or an object on the way to it.</summary>
    private static bool CanBeNull(ExcelColumnModel column) => column.IsNullable || column.Path is { CanStop: true };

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
        CanBeNull(column)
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

    public static List<string> CreateApplyColumnWidthsStatements(ExcelModel model, bool hasChoices)
    {
        var statements = CreateColumnStatements(model, hasChoices, (column, index, statements) =>
        {
            if (column.Width is { } width)
            {
                statements.Add(
                    $"ExcelGenRuntime.SetColumnWidth(ws, {index}, {width});");
            }
        });

        return statements;
    }

    public static List<string> CreateApplyColumnStylesStatements(ExcelModel model, bool hasChoices)
    {
        var statements = CreateColumnStatements(model, hasChoices, (column, index, statements) =>
        {
            AddColumnFormatStatements(column, index, statements);

            if (column.TextColor is { } textColor)
            {
                statements.Add(
                    $"ExcelGenRuntime.SetColumnTextColor(ws, {index}, {textColor.R}, {textColor.G}, {textColor.B});");
            }

            if (column.BackgroundColor is { } color)
            {
                statements.Add(
                    $"ExcelGenRuntime.SetColumnBackgroundColor(ws, {index}, {color.R}, {color.G}, {color.B});");
            }

            foreach (var style in GetStyleCombinations(model, column))
            {
                statements.Add(
                    $"ExcelGenRuntime.AddColumnStyle(ws, {index}, {GetArgbLiteral(style.TextColor)}, " +
                    $"{GetArgbLiteral(style.BackgroundColor)}, {GetBooleanLiteral(style.IsBold)});");
            }

            if (column.Total != ExcelTotal.None)
                statements.Add($"ExcelGenRuntime.SetColumnTotal(ws, {index}, ExcelTotal.{column.Total});");

            if (column.Formula is { } formula)
                statements.Add(CreateFormulaStatement(model, formula, index, hasChoices));

            AddColumnAlignmentStatements(column, index, statements);

            if (column.WrapText is { } wrapText)
            {
                statements.Add(
                    $"ExcelGenRuntime.SetColumnWrapText(ws, {index}, {GetBooleanLiteral(wrapText)});");
            }
        });

        return statements;
    }

    private static string CreateFormulaStatement(ExcelModel model, ExcelFormulaModel formula, string index, bool hasChoices)
    {
        var texts = string.Join(", ", formula.Texts.Select(GeneratorHelpers.Literal));
        var columns = string.Join(", ", formula.Columns.Select(column => hasChoices
            ? $"columns[{column}]"
            : model.Columns[column].ExcelIndex.ToString(CultureInfo.InvariantCulture)));
        return $"ExcelGenRuntime.SetColumnFormula(ws, {index}, new string[] {{ {texts} }}, new int[] {{ {columns} }});";
    }

    private static void AddColumnFormatStatements(
        ExcelColumnModel column,
        string index,
        ICollection<string> statements)
    {
        if (column.Format is { } format)
        {
            statements.Add(
                $"ExcelGenRuntime.SetColumnNumberFormat(ws, {index}, " +
                $"{GeneratorHelpers.Literal(format)});");
        }

        if (column.DateFormat != null || column.DateTimeFormat != null)
        {
            statements.Add(
                $"ExcelGenRuntime.SetColumnDateFormats(ws, {index}, " +
                $"{GeneratorHelpers.NullableLiteral(column.DateFormat)}, {GeneratorHelpers.NullableLiteral(column.DateTimeFormat)});");
        }

        var reserveWidth = column.DateType switch
        {
            ExcelDateType.DateTime or ExcelDateType.DateTimeOffset => $"ReserveDateWidth(ws, {index}, false)",
            ExcelDateType.TimeSpan => $"ReserveDateWidth(ws, {index}, true)",
            ExcelDateType.DateOnly => $"ReserveDateOnlyWidth(ws, {index})",
            ExcelDateType.TimeOnly => $"ReserveTimeOfDayWidth(ws, {index})",
            _ => null
        };
        if (reserveWidth != null)
            statements.Add($"ExcelGenRuntime.{reserveWidth};");
    }

    private static void AddColumnAlignmentStatements(
        ExcelColumnModel column,
        string index,
        ICollection<string> statements)
    {
        if (column.HorizontalAlignment is { } horizontal)
        {
            statements.Add(
                $"ExcelGenRuntime.SetColumnHorizontalAlignment(ws, {index}, " +
                $"{GetHorizontalAlignmentExpression(horizontal)});");
        }

        if (column.VerticalAlignment is { } vertical)
        {
            statements.Add(
                $"ExcelGenRuntime.SetColumnVerticalAlignment(ws, {index}, " +
                $"{GetVerticalAlignmentExpression(vertical)});");
        }
    }

    public static List<string> CreateApplyColumnVisibilityStatements(ExcelModel model, bool hasChoices)
    {
        var statements = CreateColumnStatements(model, hasChoices, (column, index, statements) =>
        {
            if (hasChoices)
            {
                var setting = $"settings.{GeneratorHelpers.EscapeKeyword(column.PropertyName)}.IsHidden";
                statements.Add($"if ({setting}) ExcelGenRuntime.SetColumnHidden(ws, {index}, true);");
            }
            else if (column.IsHidden is { } isHidden)
            {
                statements.Add(
                    $"ExcelGenRuntime.SetColumnHidden(ws, {index}, " +
                    $"{GetBooleanLiteral(isHidden)});");
            }
        });

        return statements;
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
