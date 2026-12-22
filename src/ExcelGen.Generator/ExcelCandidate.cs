using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// Result of analyzing one annotated type. <see cref="Model"/> is null when the type has errors.
/// </summary>
internal sealed record ExcelCandidate(
    ExcelTypeName Type,
    Location? Location,
    ExcelModel? Model,
    EquatableArray<DiagnosticInfo> Diagnostics);
