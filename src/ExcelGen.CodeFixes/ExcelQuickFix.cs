using System.Collections.Generic;

namespace ExcelGen.CodeFixes;

/// <summary>A change that the editor offers. Only replaces text, so comments and layout stay as they are.</summary>
internal sealed record ExcelQuickFix(string Title, IReadOnlyList<SourceEdit> Edits)
{
    public ExcelQuickFix(string title, SourceEdit edit)
        : this(title, [edit])
    {
    }
}
