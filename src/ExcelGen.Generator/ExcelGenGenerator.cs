using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.Generator;

[Generator]
public class ExcelGenGenerator : IIncrementalGenerator
{
    private const string ExcelClassAttributeName = "ExcelGen.Abstractions.ExcelClassAttribute";
    private const string ExcelColumnAttributeName = "ExcelGen.Abstractions.ExcelColumnAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) =>
                node is ClassDeclarationSyntax cds && cds.AttributeLists.Count > 0,
            transform: static (ctx, _) =>
            {
                // semantic model + symbol
                if (ctx.SemanticModel.GetDeclaredSymbol(ctx.Node) is not INamedTypeSymbol symbol)
                    return null;
                // look for ExcelClassAttribute
                var has = symbol.GetAttributes().Any(a => string.Equals(a.AttributeClass?.ToDisplayString(),
                    ExcelClassAttributeName, StringComparison.OrdinalIgnoreCase));

                return has ? symbol : null;
            }
        ).Where(static s => s is not null);

        context.RegisterSourceOutput(candidates.Collect(), static (spc, symbols) =>
        {
            var types = symbols.OfType<INamedTypeSymbol>().ToArray();
            if (types.Length == 0) return;

            // generate per-type mappers
            foreach (var t in types)
            {
                var source = GenerateMapperForType(t);
                spc.AddSource($"{Sanitize(t)}_ExcelMapper.g.cs", source);
            }

            // generate dispatcher + extension AddSheet<T>
            var dispatch = GenerateDispatcher(types);
            spc.AddSource($"ExcelGen_Dispatcher.g.cs", dispatch);

            // This shows a warning of how many classes with the ExcelAttribute were found in the targeted project
            // spc.ReportDiagnostic(Diagnostic.Create(
            //     new DiagnosticDescriptor(
            //         "EXCELGEN001",
            //         "Generator running",
            //         $"Found {types.Length} ExcelClass types",
            //         "ExcelGen",
            //         DiagnosticSeverity.Warning,
            //         true),
            //     Location.None));
        });

        // context.RegisterPostInitializationOutput(ctx =>
        // {
        //     ctx.AddSource(
        //         "ExcelGen_Heartbeat.g.cs",
        //         "// Generator is running\nnamespace ExcelGen.Runtime { internal static class _Heartbeat {} }"
        //     );
        // }); 
    }

    private static string Sanitize(INamedTypeSymbol t)
    {
        // simple sanitized file/class base name
        var name = t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat); // e.g. global::Ns.Type
        // remove punctuation to create safe file/class names; fallback to simple name
        return t.Name;
    }

    private static string? GetAttributeNamedArgument(AttributeData? attr, string name)
    {
        if (attr == null) return null;
        var arg = attr.NamedArguments.FirstOrDefault(kv =>
            string.Equals(kv.Key, name, StringComparison.InvariantCultureIgnoreCase));
        if (arg.Value.Kind == TypedConstantKind.Array || arg.Value.IsNull) return null;
        return arg.Value.Value?.ToString();
    }

    private static string? GetClassAttributeNamedArgument(INamedTypeSymbol type, string attrFullName, string argName)
    {
        var attr = type.GetAttributes().FirstOrDefault(a =>
            string.Equals(a.AttributeClass?.ToDisplayString(), attrFullName, StringComparison.OrdinalIgnoreCase));
        return GetAttributeNamedArgument(attr, argName);
    }

    private static (byte R, byte G, byte B)? GetExcelColorHex(INamedTypeSymbol type, string attributeFullName, string propertyName)
    {
        var colorStr = GetClassAttributeNamedArgument(type, attributeFullName, propertyName);
        if (string.IsNullOrEmpty(colorStr)) return null;

        if (colorStr.StartsWith("#") && colorStr.Length == 7 &&
            byte.TryParse(colorStr.Substring(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) &&
            byte.TryParse(colorStr.Substring(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) &&
            byte.TryParse(colorStr.Substring(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            return (r, g, b);
        }

        return null;
    }

    private static string GenerateMapperForType(INamedTypeSymbol type)
    {
        var fullTypeName = type.ToDisplayString(); // e.g. MyNs.Person
        var mapperClassName = $"{type.Name}_ExcelMapper";

        // class-level defaults
        var classFontSizeStr = GetClassAttributeNamedArgument(type, ExcelClassAttributeName, "FontSize");
        var classFontName = GetClassAttributeNamedArgument(type, ExcelClassAttributeName, "FontName");
        var classAutoSizeStr = GetClassAttributeNamedArgument(type, ExcelClassAttributeName, "AutoSizeColumns");
        var headerColor = GetExcelColorHex(type, ExcelClassAttributeName, "HeaderBackgroundColor");


        bool classAutoSize = false;
        if (!string.IsNullOrEmpty(classAutoSizeStr) && bool.TryParse(classAutoSizeStr, out var tmp))
            classAutoSize = tmp;
        double classFontSize = 0;
        if (!string.IsNullOrEmpty(classFontSizeStr) && double.TryParse(classFontSizeStr, NumberStyles.Any,
                CultureInfo.InvariantCulture, out var fs)) classFontSize = fs;


        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using ExcelGen.Abstractions;");
        sb.AppendLine("using ExcelGen.Runtime;");
        sb.AppendLine();
        sb.AppendLine("namespace ExcelGen.Runtime");
        sb.AppendLine("{");
        sb.AppendLine($"    internal static class {mapperClassName}");
        sb.AppendLine("    {");

        // WriteSheet method (uses ExcelWorkbook abstraction)
        sb.AppendLine(
            $"        public static void WriteSheet(ExcelWorkbook wb, string sheetName, IEnumerable<{fullTypeName}> items)");
        sb.AppendLine("        {");
        sb.AppendLine("            var ws = ExcelGenRuntime.EnsureWorksheet(wb, sheetName);");

        // apply class font defaults if provided
        if (classFontSize > 0 || !string.IsNullOrEmpty(classFontName))
        {
            // pass safe defaults (fontName string literal or null)
            var fontLiteral = string.IsNullOrEmpty(classFontName)
                ? "null"
                : Literal(classFontName);
            var fontSizeLiteral = classFontSize.ToString(CultureInfo.InvariantCulture);
            sb.AppendLine($"            ExcelGenRuntime.SetDefaultFont(ws, {fontLiteral}, {fontSizeLiteral});");
        }

        sb.AppendLine("            WriteHeader(ws);");
        sb.AppendLine("            int row = 2;");
        sb.AppendLine("            foreach (var it in items)");
        sb.AppendLine("            {");
        sb.AppendLine("                WriteRow(ws, row++, it);");
        sb.AppendLine("            }");

        // Only adjust if AutoSizeColumns true
        if (classAutoSize)
        {
            sb.AppendLine("            ExcelGenRuntime.AdjustColumnsToContents(ws);");
        }

        if (headerColor is { } c)
        {
            sb.AppendLine($"            ExcelGenRuntime.SetHeaderBackgroundColor(ws, {c.R}, {c.G}, {c.B});");
        }
        
        sb.AppendLine("        }");
        sb.AppendLine();

        // WriteHeader
        sb.AppendLine("        public static void WriteHeader(ExcelWorksheet ws)");
        sb.AppendLine("        {");

        var props = type.GetMembers().OfType<IPropertySymbol>().Where(p => !p.IsStatic && p.GetMethod != null)
            .ToArray();
        int col = 1;
        foreach (var p in props)
        {
            var attr = p.GetAttributes().FirstOrDefault(a => string.Equals(a.AttributeClass?.ToDisplayString(),
                ExcelColumnAttributeName, StringComparison.OrdinalIgnoreCase));

            var header = GetAttributeNamedArgument(attr, "ColumnName") ?? p.Name;
            sb.AppendLine($"            ExcelGenRuntime.SetHeaderCell(ws, 1, {col}, {Literal(header)});");

            var widthStr = GetAttributeNamedArgument(attr, "Width");
            if (!string.IsNullOrEmpty(widthStr) &&
                double.TryParse(widthStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var w))
            {
                // treat width as Excel character units; if users wish pixels, we can later handle a WidthUnit
                sb.AppendLine(
                    $"            ExcelGenRuntime.SetColumnWidth(ws, {col}, {w.ToString(CultureInfo.InvariantCulture)});");
            }

            col++;
        }

        sb.AppendLine("        }");
        sb.AppendLine();

        // WriteRow
        sb.AppendLine($"        public static void WriteRow(ExcelWorksheet ws, int rowIndex, {fullTypeName} item)");
        sb.AppendLine("        {");
        col = 1;
        foreach (var p in props)
        {
            var attr = p.GetAttributes().FirstOrDefault(a => string.Equals(a.AttributeClass?.ToDisplayString(),
                ExcelColumnAttributeName, StringComparison.OrdinalIgnoreCase));

            sb.AppendLine($"            ExcelGenRuntime.SetCellValue(ws, rowIndex, {col}, item.{p.Name});");

            var fmt = GetAttributeNamedArgument(attr, "Format");
            if (!string.IsNullOrEmpty(fmt))
            {
                sb.AppendLine($"            ExcelGenRuntime.SetCellNumberFormat(ws, rowIndex, {col}, {Literal(fmt)});");
            }

            col++;
        }

        sb.AppendLine("        }"); // end WriteRow
        sb.AppendLine("    }"); // end class
        sb.AppendLine("}"); // end namespace

        return sb.ToString();
    }

    private static string GenerateDispatcher(INamedTypeSymbol[] types)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using ExcelGen.Abstractions;");
        sb.AppendLine();
        sb.AppendLine("namespace ExcelGen.Runtime");
        sb.AppendLine("{");
        sb.AppendLine("    internal static class ExcelMapper<T>");
        sb.AppendLine("    {");
        sb.AppendLine(
            "        public static void WriteSheet(ExcelWorkbook wb, string sheetName, IEnumerable<T> items)");
        sb.AppendLine("        {");

        foreach (var t in types)
        {
            var full = t.ToDisplayString();
            sb.AppendLine($"            if (typeof(T) == typeof({full}))");
            sb.AppendLine("            {");
            sb.AppendLine(
                $"                {t.Name}_ExcelMapper.WriteSheet(wb, sheetName, (IEnumerable<{full}>)items);");
            sb.AppendLine("                return;");
            sb.AppendLine("            }");
        }

        sb.AppendLine(
            "            throw new NotSupportedException($\"No Excel mapper generated for type {typeof(T).FullName}\");");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();

        // single generic AddSheet extension
        sb.AppendLine("    public static class ExcelGenExtensions");
        sb.AppendLine("    {");
        sb.AppendLine(
            "        public static void AddSheet<T>(this ExcelWorkbook wb, string sheetName, IEnumerable<T> items)");
        sb.AppendLine("        {");
        sb.AppendLine("            ExcelMapper<T>.WriteSheet(wb, sheetName, items);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();

        // strongly-typed ToExcel convenience methods (one per detected type)
        foreach (var t in types)
        {
            var full = t.ToDisplayString();
            // class name for default sheet name
            var defaultSheetName = t.Name;
            sb.AppendLine($"    public static class {t.Name}_ExcelConvenience");
            sb.AppendLine("    {");
            sb.AppendLine(
                $"        public static ExcelWorkbook ToExcel(this IEnumerable<{full}> items, string? sheetName = null)");
            sb.AppendLine("        {");
            sb.AppendLine($"            var wb = WorkbookFactory.Create();");
            sb.AppendLine($"            wb.AddSheet(sheetName ?? {Literal(defaultSheetName)}, items);");
            sb.AppendLine($"            return wb;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine();
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string Literal(string s) => "@\"" + s.Replace("\"", "\"\"") + "\"";
}