using System;

namespace ExcelGen;

/// <summary>
/// Changes the style of a cell, or of a whole row when used on a class, for items where a <c>bool</c> property is true.
/// The first style of the column and the first style of the class that apply are combined. The column goes first.
/// </summary>
/// <param name="condition">The name of a public <c>bool</c> property of the class. It does not need to be a column.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, AllowMultiple = true)]
public sealed class ExcelStyleWhenAttribute(string condition) : Attribute
{
    /// <summary>
    /// The name of the property that decides whether the style applies.
    /// </summary>
    public string Condition { get; } = condition;

    /// <summary>
    /// Text color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? TextColor { get; set; }

    /// <summary>
    /// Background color as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? BackgroundColor { get; set; }

    /// <summary>
    /// Whether the text is bold.
    /// </summary>
    public bool Bold { get; set; }
}
