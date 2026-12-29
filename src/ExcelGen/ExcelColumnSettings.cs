using System;

namespace ExcelGen;

/// <summary>
/// The choices for one column of an export, made in <c>ToExcel</c> or <c>AddSheet</c>. They start with the settings of
/// <see cref="ExcelColumnAttribute"/>.
/// </summary>
/// <example><c>people.ToExcel(columns => columns.Salary.Remove())</c></example>
public sealed class ExcelColumnSettings
{
    private string _header;
    private bool _isHidden;
    private bool _isComplete;

    internal ExcelColumnSettings(string header, bool isHidden)
    {
        _header = header;
        _isHidden = isHidden;
    }

    /// <summary>
    /// The text in the header row. Cannot be empty.
    /// </summary>
    public string Header
    {
        get => _header;
        set
        {
            EnsureNotComplete();
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("The header of a column cannot be empty.", nameof(value));

            _header = value;
        }
    }

    /// <summary>
    /// Whether the column is hidden. Readers of the file can show it again, so use <see cref="Remove"/> for
    /// confidential data.
    /// </summary>
    public bool IsHidden
    {
        get => _isHidden;
        set
        {
            EnsureNotComplete();
            _isHidden = value;
        }
    }

    internal bool IsRemoved { get; private set; }

    /// <summary>
    /// Leaves the column out of the file, including its values. The columns after it move up.
    /// </summary>
    public void Remove()
    {
        EnsureNotComplete();
        IsRemoved = true;
    }

    internal void Complete() => _isComplete = true;

    private void EnsureNotComplete()
    {
        if (_isComplete)
            throw new InvalidOperationException("Columns can only be changed inside the call to ToExcel or AddSheet.");
    }
}
