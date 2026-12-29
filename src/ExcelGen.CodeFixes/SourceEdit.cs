using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ExcelGen.CodeFixes;

internal sealed record SourceEdit(SyntaxTree Tree, TextSpan Span, string Text);
