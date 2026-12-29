using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ExcelGen.Generator;

/// <summary>
/// Creates everything for exports that change their columns: a class with a property for each column, the methods
/// that accept it, and their part of the mapper. This is written as text with its own layout, because letting the
/// compiler parse and lay out this much code more than doubled the time that generating takes.
/// </summary>
internal static class ExcelColumnChoicesEmitter
{
    private const string NewLine = "\r\n";

    public static string Emit(ExcelModel model, string nullable, bool supportsAsync)
    {
        string[] lists = supportsAsync ? ["IEnumerable", "IAsyncEnumerable"] : ["IEnumerable"];
        var source = new StringBuilder();
        source.Append(NewLine).Append(NewLine);
        AppendBlock(source, "namespace ExcelGen.Runtime", indent: 0, () =>
            AppendBlock(source, $"internal static partial class {model.Type.Name}_ExcelMapper", indent: 1, () =>
                AppendMapperMethods(source, model, nullable, lists)));
        source.Append(NewLine);
        AppendBlock(source, "namespace ExcelGen", indent: 0, () =>
        {
            AppendLines(source, GeneratorHelpers.GeneratedCodeAttribute, indent: 1);
            AppendBlock(source, $"public sealed class {GetClassName(model.Type)}", indent: 1, () =>
                AppendColumnProperties(source, model));
            source.Append(NewLine);
            AppendLines(source, GeneratorHelpers.GeneratedCodeAttribute, indent: 1);
            AppendBlock(source, $"public static class {GetClassName(model.Type)}Extensions", indent: 1, () =>
            {
                foreach (var list in lists)
                    AppendExtensionMethods(source, model.Type, nullable, list);
            });
        });
        return source.ToString();
    }

    private static string GetClassName(ExcelTypeName type) => $"{type.Name}_ExcelColumns";

    private static void AppendMapperMethods(StringBuilder source, ExcelModel model, string nullable, string[] lists)
    {
        const string columns = "int[] columns";
        var settings = $"{GetClassName(model.Type)} settings, {columns}";
        foreach (var list in lists)
        {
            AppendMethod(
                source,
                $"void AddSheet(ExcelWorkbook wb, string sheetName, {list}<{model.Type.FullName}> items, global::System.Action<{GetClassName(model.Type)}> choose)",
                CreateAddSheetStatements(model, list));
        }

        AppendMethod(source, $"void StartSheet(ExcelWorksheet ws, {settings})", ExcelMapperEmitter.CreateStartSheetStatements(model, hasChoices: true));
        AppendMethod(
            source,
            $"void WriteSheet(ExcelWorksheet ws, IEnumerable<{model.Type.FullName}> items, {settings})",
            ExcelMapperEmitter.CreateWriteSheetStatements(model, hasChoices: true));
        AppendMethod(source, $"void WriteHeader(ExcelWorksheet ws, {settings})", ExcelMapperEmitter.CreateWriteHeaderStatements(model, hasChoices: true));
        AppendMethod(
            source,
            $"void WriteRow(ExcelWorksheet ws, int rowIndex, {model.Type.FullName} item, {columns})",
            ExcelMapperEmitter.CreateWriteRowStatements(model, nullable, hasChoices: true));
        AppendMethod(source, $"void ApplyColumnStyles(ExcelWorksheet ws, {columns})", ExcelMapperEmitter.CreateApplyColumnStylesStatements(model, hasChoices: true));
        AppendMethod(source, $"void ApplyExplicitColumnWidths(ExcelWorksheet ws, {columns})", ExcelMapperEmitter.CreateApplyColumnWidthsStatements(model, hasChoices: true));
        AppendMethod(source, $"void ApplyColumnVisibility(ExcelWorksheet ws, {settings})", ExcelMapperEmitter.CreateApplyColumnVisibilityStatements(model, hasChoices: true));
    }

    /// <summary>Creates the body of the method that asks for the choices and adds the sheet.</summary>
    private static List<string> CreateAddSheetStatements(ExcelModel model, string list)
    {
        var columns = model.Columns;
        var positions = string.Join(", ", columns.Select(static column => column.ExcelIndex));
        var settings = string.Join(", ", columns.Select(static column => $"settings.{GeneratorHelpers.EscapeKeyword(column.PropertyName)}"));
        var statements = new List<string>
        {
            "if (choose == null)" + NewLine + "    throw new global::System.ArgumentNullException(\"columns\");",
            $"var settings = new {GetClassName(model.Type)}();",
            "choose(settings);",
            $"var columns = ExcelGenRuntime.CompleteColumns(new int[] {{ {positions} }}, new ExcelColumnSettings[] {{ {settings} }});"
        };

        var checkboxes = string.Join(" || ", columns
            .Select(static (column, index) => (column, index))
            .Where(static pair => pair.column.Boolean is { Style: ExcelBooleanStyle.Checkbox })
            .Select(static pair => $"columns[{pair.index}] != 0"));
        if (checkboxes.Length > 0)
            statements.Add($"if ({checkboxes}){NewLine}    ExcelGenRuntime.EnableCheckboxes(wb);");

        var writeTotals = model.HasTotals
            ? $"(ws, row) => ExcelGenRuntime.WriteTotals(ws, row, columns, {GeneratorHelpers.Literal(model.TotalLabel)})"
            : "null";
        statements.Add(list is "IEnumerable"
            ? "ExcelGenRuntime.AddSheet(wb, sheetName, items, (ws, list) => WriteSheet(ws, list, settings, columns));"
            : $"ExcelGenRuntime.{GeneratorNames.AddAsyncSheetMethod}(wb, sheetName, items, ws => StartSheet(ws, settings, columns), " +
              $"(ws, row, item) => WriteRow(ws, row, item, columns), {writeTotals});");
        return statements;
    }

    private static void AppendColumnProperties(StringBuilder source, ExcelModel model)
    {
        foreach (var column in model.Columns)
        {
            var name = GeneratorHelpers.Literal(column.ColumnName);
            var isHidden = column.IsHidden == true ? "true" : "false";
            AppendLines(
                source,
                $"public global::ExcelGen.ExcelColumnSettings {GeneratorHelpers.EscapeKeyword(column.PropertyName)} {{ get; }} = " +
                $"global::ExcelGen.Runtime.ExcelGenRuntime.CreateColumnSettings({name}, {isHidden});",
                indent: 2);
        }
    }

    private static void AppendExtensionMethods(StringBuilder source, ExcelTypeName type, string nullable, string list)
    {
        var addSheet = $"Runtime.{type.Name}_ExcelMapper.AddSheet";
        var columns = $"global::System.Action<{GetClassName(type)}> columns";
        AppendMethod(
            source,
            $"void AddSheet(this ExcelWorkbook wb, string sheetName, {list}<{type.FullName}> items, {columns})",
            [$"{addSheet}(wb, sheetName, items, columns);"]);
        AppendMethod(
            source,
            $"ExcelWorkbook ToExcel(this {list}<{type.FullName}> items, {columns}, string{nullable} sheetName = null)",
            [
                "var wb = new ExcelWorkbook();",
                $"{addSheet}(wb, sheetName ?? \"{ExcelDispatcherEmitter.GetDefaultSheetName(type)}\", items, columns);",
                "return wb;"
            ]);
    }

    private static void AppendMethod(StringBuilder source, string signature, IReadOnlyList<string> statements)
    {
        if (source[source.Length - NewLine.Length - 1] != '{')
            source.Append(NewLine);
        AppendBlock(source, "public static " + signature, indent: 2, () =>
        {
            foreach (var statement in statements)
                AppendLines(source, statement, indent: 3);
        });
    }

    private static void AppendBlock(StringBuilder source, string start, int indent, System.Action appendContent)
    {
        AppendLines(source, start, indent);
        AppendLines(source, "{", indent);
        appendContent();
        AppendLines(source, "}", indent);
    }

    // Literals never contain a line break, so this only indents code.
    private static void AppendLines(StringBuilder source, string lines, int indent) =>
        source.Append(' ', indent * 4).Append(lines.Replace(NewLine, NewLine + new string(' ', indent * 4))).Append(NewLine);
}
