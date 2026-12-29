using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator;

/// <summary>
/// Finds the names in braces, and mistakes in the formula. Excel refuses to open a file with a formula that it cannot
/// read, so those mistakes must be found here. Unknown functions are fine: Excel shows #NAME? for them.
/// </summary>
internal sealed class ExcelFormulaParser
{
    private const int MaximumLength = 8192;
    private const int MaximumTextLength = 255;
    private const int MaximumCellLength = 10;
    private const int MaximumDepth = 64;
    private const string NotClosed = "a parenthesis is not closed";
    private static readonly string[] Operators = ["<=", ">=", "<>", "+", "-", "*", "/", "^", "&", "=", "<", ">"];
    private static readonly char[] InvalidSheetCharacters = ['?', '*', '[', ']', ':', '/', '\\'];
    private static readonly string[] Errors = ["#N/A", "#REF!", "#VALUE!", "#DIV/0!", "#NAME?", "#NUM!", "#NULL!"];

    private const RegexOptions PatternOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private static readonly Regex CellPattern = new(@"^\$?[A-Z]{1,3}\$?[1-9][0-9]{0,6}$", PatternOptions, Timeout);

    // R and C stand for rows and columns in another notation of Excel, so they cannot be names.
    private static readonly Regex NamePattern = new(@"^(?!(R[0-9]*)?(C[0-9]*)?$|R[0-9]+C)[\p{L}_][\p{L}0-9_.]*$", PatternOptions, Timeout);

    /// <summary>Whole columns or rows, such as A:B or 1:2.</summary>
    private static readonly Regex WholeRangePattern = new(
        @"\G(\$?[A-Z]{1,3}:\$?[A-Z]{1,3}|\$?[1-9][0-9]{0,6}:\$?[1-9][0-9]{0,6})(?![\p{L}0-9_.$!(:])", PatternOptions, Timeout);

    private readonly string _text;
    private readonly List<string> _texts = [];
    private readonly List<string> _names = [];
    private int _position;
    private int _textStart;
    private string? _problem;

    /// <summary>Whether the last value or expression stands for cells, instead of for a result.</summary>
    private bool _isReference;

    /// <summary>Whether the last value is a single cell, which can be the start or end of a range.</summary>
    private bool _isCell;

    private ExcelFormulaParser(string text)
    {
        _text = text;
    }

    private char Current => _position < _text.Length ? _text[_position] : '\0';

    public static bool TryParse(
        string text,
        [NotNullWhen(true)] out ExcelFormula? formula,
        [NotNullWhen(false)] out string? problem)
    {
        formula = null;
        var parser = new ExcelFormulaParser(RemoveEqualsSign(text));
        problem = parser.FindProblem();
        if (problem != null)
            return false;

        parser._texts.Add(parser._text.Substring(parser._textStart));
        formula = new ExcelFormula(parser._texts, parser._names);
        return true;
    }

    // People are used to typing it in Excel, but it is not part of the formula in the file.
    private static string RemoveEqualsSign(string text)
    {
        var trimmed = text.Trim();
        return trimmed.StartsWith("=", StringComparison.Ordinal) ? trimmed.Substring(1).TrimStart() : trimmed;
    }

    private string? FindProblem()
    {
        if (_text.Length == 0)
            return "it is empty";
        if (_text.Any(static character => char.IsControl(character) && character is not ('\r' or '\n')))
            return "it contains a tab or another control character";
        if (!ParseExpression(depth: 0))
            return _problem;
        if (_position < _text.Length)
            return Current switch
            {
                ')' => "a parenthesis is closed but was never opened",
                ',' => "a comma can only be used between arguments; decimals need a point",
                _ => GetSeparatorProblem()
            };

        return _text.Length + _names.Count * MaximumCellLength > MaximumLength ? "it is longer than Excel allows" : null;
    }

    /// <summary>Reads values with operators between them, and stops at the first character after that.</summary>
    private bool ParseExpression(int depth)
    {
        if (depth > MaximumDepth)
            return Fail("it has more than 64 levels of parentheses");

        var isReference = true;
        do
        {
            SkipSpaces();
            var start = _position;
            while (Current is '+' or '-' or '@')
            {
                _position++;
                SkipSpaces();
            }

            isReference &= start == _position;
            if (!ParseRange(depth))
                return false;

            isReference &= _isReference && Current != '%';
            while (Current == '%')
            {
                _position++;
                SkipSpaces();
            }

            _isReference = isReference;
            isReference = false;
        }
        while (TrySkipAny(Operators));

        return true;
    }

    /// <summary>Reads a value, or two cells with a colon between them.</summary>
    private bool ParseRange(int depth)
    {
        if (!ParseValue(depth))
            return false;

        SkipSpaces();
        if (Current != ':')
            return true;

        _position++;
        SkipSpaces();
        var isFirstCell = _isCell;
        var start = _position;
        if (!ParseValue(depth))
            return false;

        // A sheet is only written before the first cell.
        if (!isFirstCell || !_isCell || _text.IndexOf('!', start, _position - start) >= 0)
            return Fail("a range needs a cell on both sides of ':', such as {First}:{Last}");

        SkipSpaces();
        return true;
    }

    private bool ParseValue(int depth)
    {
        _isReference = _isCell = false;
        if (TrySkipWholeRange())
            return true;

        switch (Current)
        {
            case '\0':
                return Fail("a value is missing at the end");
            case '"':
                return SkipText();
            case '(':
                return ParseGroup(depth);
            case '{':
                return ParseBraces();
            case '#':
                return TrySkipAny(Errors) || FailAtCurrent();
            case '[':
                return Fail("it contains '['; put property names in braces, such as {Price}");
            case '\'':
                return ParseQuotedSheet(depth);
            case '.' or (>= '0' and <= '9'):
                return ParseNumber();
            default:
                return IsNameCharacter(Current) ? ParseName(depth) : FailAtCurrent();
        }
    }

    private bool TrySkipWholeRange()
    {
        var match = WholeRangePattern.Match(_text, _position);
        _position += match.Length;
        return _isReference = match.Success;
    }

    private bool ParseQuotedSheet(int depth)
    {
        var start = _position + 1;
        if (!SkipQuoted('\''))
            return false;
        if (Current != '!' || _text.IndexOfAny(InvalidSheetCharacters, start, _position - start) >= 0)
            return Fail("a name in single quotes must be that of a sheet, such as 'My rates'!A1");

        _position++;
        return ParseName(depth, isOnSheet: true);
    }

    /// <summary>Reads a function, cell or other name.</summary>
    private bool ParseName(int depth, bool isOnSheet = false)
    {
        if (isOnSheet && TrySkipWholeRange())
            return true;

        var start = _position;
        while (IsNameCharacter(Current))
            _position++;

        var name = _text.Substring(start, _position - start);
        _isCell = CellPattern.IsMatch(name);
        _isReference = !name.Equals("TRUE", StringComparison.OrdinalIgnoreCase) && !name.Equals("FALSE", StringComparison.OrdinalIgnoreCase);
        if (Current == '!' && !isOnSheet && !_isCell && NamePattern.IsMatch(name))
        {
            _position++;
            return ParseName(depth, isOnSheet: true);
        }

        if (Current == '(' && !isOnSheet && NamePattern.IsMatch(name))
            return ParseArguments(depth, name);
        return _isCell || NamePattern.IsMatch(name) || Fail($"'{name}' is not a cell or name");
    }

    /// <summary>Reads the arguments of a function, which can be empty.</summary>
    private bool ParseArguments(int depth, string name)
    {
        var areReferences = new List<bool>();
        _position++;
        SkipSpaces();
        while (Current != ')' || areReferences.Count > 0)
        {
            SkipSpaces();
            _isReference = false;
            if (Current is not (',' or ')') && !ParseExpression(depth + 1))
                return false;

            areReferences.Add(_isReference);
            if (Current == ')')
                break;
            if (Current != ',')
                return Fail(Current == '\0' ? NotClosed : GetSeparatorProblem());
            _position++;
        }

        _position++;
        _isCell = false;
        _isReference = ExcelFunctions.ReturnsReference(name);
        return ExcelFunctions.GetArgumentProblem(name, areReferences) is not { } problem || Fail(problem);
    }

    private bool ParseGroup(int depth)
    {
        _position++;
        if (!ParseExpression(depth + 1))
            return false;
        if (Current != ')')
            return Fail(Current == '\0' ? NotClosed : GetSeparatorProblem());

        _position++;
        _isCell = false;
        return true;
    }

    private bool ParseNumber()
    {
        var start = _position;
        SkipDigits();
        if (Current == '.')
        {
            _position++;
            SkipDigits();
        }

        if (_position - start == 1 && _text[start] == '.')
            return FailAtCurrent();

        if (Current is 'e' or 'E')
        {
            _position++;
            if (Current is '+' or '-')
                _position++;
            SkipDigits();
        }

        // "1E" and "1E+" are not complete.
        if (!IsNameCharacter(Current) && _text[_position - 1] is ('.' or (>= '0' and <= '9')))
            return true;

        while (IsNameCharacter(Current))
            _position++;
        return Fail($"'{_text.Substring(start, _position - start)}' is not a number");
    }

    /// <summary>Reads the name of a property, or a list of fixed values such as {1,2,3}.</summary>
    private bool ParseBraces()
    {
        var end = _text.IndexOf('}', _position);
        if (end < 0)
            return Fail("a brace is not closed");

        var name = _text.Substring(_position + 1, end - _position - 1).Trim();
        var identifier = name.StartsWith("@", StringComparison.Ordinal) ? name.Substring(1) : name;
        if (!SyntaxFacts.IsValidIdentifier(identifier))
            return ParseFixedValues(name);

        _texts.Add(_text.Substring(_textStart, _position - _textStart));
        _names.Add(identifier);
        _position = _textStart = end + 1;
        _isReference = _isCell = true;
        return true;
    }

    private bool ParseFixedValues(string content)
    {
        var column = 0;
        int? rowLength = null;
        do
        {
            _position++;
            SkipSpaces();
            var isNegative = Current == '-';
            if (isNegative)
                _position++;
            var isValue = Current switch
            {
                '.' or (>= '0' and <= '9') => ParseNumber(),
                _ when isNegative => false,
                '"' => SkipText(),
                '#' => TrySkipAny(Errors),
                _ => TrySkipAny(["TRUE", "FALSE"])
            };
            SkipSpaces();
            if (!isValue || Current is not (',' or ';' or '}'))
                return Fail($"'{{{content}}}' is not the name of a property");

            column++;
            if (Current == ',')
                continue;
            if (column != (rowLength ??= column))
                return Fail($"the rows of '{{{content}}}' do not have the same length");
            column = 0;
        }
        while (Current != '}');

        _position++;
        return true;
    }

    private bool SkipText()
    {
        var start = _position + 1;
        if (!SkipQuoted('"'))
            return false;

        var length = _position - 1 - start;
        return length <= MaximumTextLength || Fail("a text in quotes is longer than 255 characters");
    }

    private bool SkipQuoted(char quote)
    {
        do
        {
            var end = _text.IndexOf(quote, _position + 1);
            if (end < 0)
                return Fail("a quote is not closed");
            _position = end + 1;
        }
        while (Current == quote); // Two quotes stand for one in the text.

        return true;
    }

    private bool TrySkipAny(string[] options)
    {
        var option = Array.Find(options, option => string.CompareOrdinal(_text, _position, option, 0, option.Length) == 0);
        _position += option?.Length ?? 0;
        return option != null;
    }

    private void SkipSpaces()
    {
        while (Current is ' ' or '\r' or '\n')
            _position++;
    }

    private void SkipDigits()
    {
        while (Current is >= '0' and <= '9')
            _position++;
    }

    private string GetSeparatorProblem() => Current == ';'
        ? "arguments must be separated by ',' instead of ';'"
        : $"an operator or comma is missing before '{GetRest()}'";

    private bool FailAtCurrent() => Fail(Current == '\0' ? "a value is missing at the end" : $"a value is missing before '{GetRest()}'");

    private string GetRest() => _text.Length - _position <= 20 ? _text.Substring(_position) : _text.Substring(_position, 20) + "...";

    private bool Fail(string problem)
    {
        _problem = problem;
        return false;
    }

    private static bool IsNameCharacter(char character) =>
        char.IsLetterOrDigit(character) || character is '_' or '.' or '$';
}
