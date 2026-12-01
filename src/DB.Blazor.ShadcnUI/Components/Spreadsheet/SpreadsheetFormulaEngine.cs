using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The compact spreadsheet formula engine. It supports A1 cell references, rectangular ranges,
/// arithmetic, comparisons, concatenation, parentheses, percentages and the functions
/// <c>SUM</c>, <c>AVERAGE</c>, <c>MIN</c>, <c>MAX</c>, <c>COUNT</c>, <c>COUNTA</c>, <c>IF</c>,
/// <c>IFERROR</c>, <c>ABS</c>, <c>ROUND</c>, <c>CONCAT</c>/<c>CONCATENATE</c>, <c>AND</c> and
/// <c>OR</c>.
/// </summary>
/// <remarks>
/// <para>
/// It is a deliberately small engine, not a spreadsheet application: there are no external
/// packages, no arrays, no lookup functions, no sheet-qualified references and no locale-specific
/// decimal separators. Numbers use the invariant culture.
/// </para>
/// <para>
/// The public overloads evaluate a formula against a caller-supplied value map. <see cref="Spreadsheet"/>
/// uses the same evaluator internally with a resolver that recursively evaluates other formula
/// cells and reports a circular reference as <see cref="SpreadsheetErrors.Reference"/>.
/// </para>
/// </remarks>
public static class SpreadsheetFormula
{
    /// <summary>Evaluates a formula, resolving cell references with a callback.</summary>
    /// <param name="formula">The formula, with or without a leading <c>=</c>.</param>
    /// <param name="resolve">
    /// Resolves an A1 reference (for example <c>B3</c>) to a literal value or an error string. Missing
    /// values should be <see langword="null"/>.
    /// </param>
    /// <returns>
    /// A <see cref="double"/>, <see cref="string"/>, <see cref="bool"/> or an error string such as
    /// <c>#DIV/0!</c>.
    /// </returns>
    public static object? Evaluate(string? formula, Func<string, object?> resolve)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        var evaluator = new FormulaEvaluator((row, column) =>
        {
            var reference = SpreadsheetReference.ToReference(row, column);
            return resolve(reference);
        });

        return evaluator.Evaluate(formula);
    }

    /// <summary>Evaluates a formula against a map of A1 references to values.</summary>
    /// <param name="formula">The formula, with or without a leading <c>=</c>.</param>
    /// <param name="values">The values keyed by A1 reference; a missing key is an empty cell.</param>
    /// <returns>A number, text, boolean or an error string.</returns>
    public static object? Evaluate(string? formula, IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Evaluate(formula, reference =>
            values.TryGetValue(reference, out var value) ? value : null);
    }

    /// <summary>Converts a value to the text the grid, CSV and XLSX writers use.</summary>
    /// <param name="value">The value to print.</param>
    /// <returns>An invariant-culture representation; <see langword="null"/> is an empty string.</returns>
    public static string ToText(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        bool flag => flag ? "TRUE" : "FALSE",
        DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset offset => offset.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        char character => character.ToString(),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>Whether a value is one of the engine's error strings.</summary>
    /// <param name="value">The value to inspect.</param>
    public static bool IsError(object? value) =>
        value is string text && text.Length > 1 && text[0] == '#' &&
        (text[^1] == '!' || text[^1] == '?' ||
         text.StartsWith("#N/A", StringComparison.OrdinalIgnoreCase) ||
         text.StartsWith("#CIRC", StringComparison.OrdinalIgnoreCase));

    internal static bool TryToNumber(object? value, out double number)
    {
        switch (value)
        {
            case null:
                number = 0;
                return true;
            case double doubleValue when double.IsFinite(doubleValue):
                number = doubleValue;
                return true;
            case float floatValue when float.IsFinite(floatValue):
                number = floatValue;
                return true;
            case decimal decimalValue:
                number = (double)decimalValue;
                return true;
            case bool flag:
                number = flag ? 1 : 0;
                return true;
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return true;
            case DateTime dateTime:
                number = dateTime.ToOADate();
                return true;
            case string text when double.TryParse(
                text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed) &&
                double.IsFinite(parsed):
                number = parsed;
                return true;
            default:
                number = 0;
                return false;
        }
    }
}

/// <summary>Evaluates parsed formulas against a cell resolver and caches the parsed trees.</summary>
internal sealed class FormulaEvaluator
{
    private readonly Func<int, int, object?> _getCell;
    private readonly Dictionary<string, FormulaNode?> _parsed = new(StringComparer.Ordinal);

    public FormulaEvaluator(Func<int, int, object?> getCell) => _getCell = getCell;

    public object? GetCell(int row, int column) =>
        row < 0 || column < 0 ? SpreadsheetErrors.Reference : _getCell(row, column);

    public object? Evaluate(string? formula)
    {
        if (string.IsNullOrWhiteSpace(formula))
        {
            return SpreadsheetErrors.Value;
        }

        var text = formula.Trim();
        if (text[0] == '=')
        {
            text = text[1..].Trim();
        }

        if (text.Length == 0)
        {
            return SpreadsheetErrors.Value;
        }

        if (!_parsed.TryGetValue(text, out var node))
        {
            try
            {
                node = new FormulaParser(text).Parse();
            }
            catch (FormulaParseException exception)
            {
                node = new ErrorNode(exception.Message);
            }

            _parsed[text] = node;
        }

        if (node is null)
        {
            return SpreadsheetErrors.Value;
        }

        try
        {
            var value = node.Evaluate(this);
            return value is RangeValue ? SpreadsheetErrors.Value : value;
        }
        catch (FormulaEvaluationException exception)
        {
            return exception.Message;
        }
        catch (DivideByZeroException)
        {
            return SpreadsheetErrors.DivideByZero;
        }
        catch (OverflowException)
        {
            return SpreadsheetErrors.Value;
        }
    }
}

internal interface IFormulaNode
{
    object? Evaluate(FormulaEvaluator evaluator);
}

internal abstract class FormulaNode : IFormulaNode
{
    public abstract object? Evaluate(FormulaEvaluator evaluator);
}

/// <summary>A range value is only meaningful while a function consumes it.</summary>
internal sealed class RangeValue
{
    public RangeValue(IReadOnlyList<object?> values) => Values = values;

    public IReadOnlyList<object?> Values { get; }
}

internal sealed class FormulaParseException : Exception
{
    public FormulaParseException(string message)
        : base(message)
    {
    }
}

internal sealed class FormulaEvaluationException : Exception
{
    public FormulaEvaluationException(string message)
        : base(message)
    {
    }
}

internal enum FormulaTokenType
{
    Number,
    Text,
    Identifier,
    Error,
    Operator,
    LeftParenthesis,
    RightParenthesis,
    Comma,
    Colon,
    End,
}

internal readonly record struct FormulaToken(FormulaTokenType Type, string Text, int Position);

internal sealed class FormulaTokenizer
{
    private readonly string _text;
    private int _position;

    public FormulaTokenizer(string text) => _text = text;

    public List<FormulaToken> Tokenize()
    {
        var tokens = new List<FormulaToken>();
        while (_position < _text.Length)
        {
            var character = _text[_position];
            if (char.IsWhiteSpace(character))
            {
                _position++;
                continue;
            }

            var start = _position;
            if (char.IsAsciiDigit(character) ||
                (character == '.' && _position + 1 < _text.Length && char.IsAsciiDigit(_text[_position + 1])))
            {
                tokens.Add(ReadNumber());
                continue;
            }

            if (character == '"')
            {
                tokens.Add(ReadText());
                continue;
            }

            if (character == '#')
            {
                tokens.Add(ReadError());
                continue;
            }

            if (char.IsAsciiLetter(character) || character is '$' or '_')
            {
                tokens.Add(ReadIdentifier());
                continue;
            }

            switch (character)
            {
                case '(':
                    tokens.Add(new FormulaToken(FormulaTokenType.LeftParenthesis, "(", start));
                    _position++;
                    continue;
                case ')':
                    tokens.Add(new FormulaToken(FormulaTokenType.RightParenthesis, ")", start));
                    _position++;
                    continue;
                case ',':
                    tokens.Add(new FormulaToken(FormulaTokenType.Comma, ",", start));
                    _position++;
                    continue;
                case ':':
                    tokens.Add(new FormulaToken(FormulaTokenType.Colon, ":", start));
                    _position++;
                    continue;
                case '<' when Next() == '=':
                case '>' when Next() == '=':
                case '<' when Next() == '>':
                    tokens.Add(new FormulaToken(FormulaTokenType.Operator, _text.Substring(start, 2), start));
                    _position += 2;
                    continue;
                case '+' or '-' or '*' or '/' or '^' or '&' or '%' or '=' or '<' or '>':
                    tokens.Add(new FormulaToken(FormulaTokenType.Operator, character.ToString(), start));
                    _position++;
                    continue;
                default:
                    throw new FormulaParseException(SpreadsheetErrors.Value);
            }
        }

        tokens.Add(new FormulaToken(FormulaTokenType.End, string.Empty, _text.Length));
        return tokens;
    }

    private char Next() => _position + 1 < _text.Length ? _text[_position + 1] : '\0';

    private FormulaToken ReadNumber()
    {
        var start = _position;
        while (_position < _text.Length && char.IsAsciiDigit(_text[_position]))
        {
            _position++;
        }

        if (_position < _text.Length && _text[_position] == '.')
        {
            _position++;
            while (_position < _text.Length && char.IsAsciiDigit(_text[_position]))
            {
                _position++;
            }
        }

        if (_position < _text.Length && _text[_position] is 'e' or 'E')
        {
            _position++;
            if (_position < _text.Length && _text[_position] is '+' or '-')
            {
                _position++;
            }

            var exponentStart = _position;
            while (_position < _text.Length && char.IsAsciiDigit(_text[_position]))
            {
                _position++;
            }

            if (_position == exponentStart)
            {
                throw new FormulaParseException(SpreadsheetErrors.Value);
            }
        }

        var text = _text[start.._position];
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            throw new FormulaParseException(SpreadsheetErrors.Value);
        }

        return new FormulaToken(FormulaTokenType.Number, text, start);
    }

    private FormulaToken ReadText()
    {
        var start = _position;
        _position++;
        var builder = new StringBuilder();
        while (_position < _text.Length)
        {
            var character = _text[_position++];
            if (character == '"')
            {
                if (_position < _text.Length && _text[_position] == '"')
                {
                    builder.Append('"');
                    _position++;
                    continue;
                }

                return new FormulaToken(FormulaTokenType.Text, builder.ToString(), start);
            }

            builder.Append(character);
        }

        throw new FormulaParseException(SpreadsheetErrors.Value);
    }

    private FormulaToken ReadError()
    {
        var start = _position;
        string[] known = ["#DIV/0!", "#VALUE!", "#NAME?", "#REF!", "#CIRC!", "#N/A"];
        foreach (var candidate in known)
        {
            if (start + candidate.Length <= _text.Length &&
                string.Compare(_text, start, candidate, 0, candidate.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                _position += candidate.Length;
                return new FormulaToken(FormulaTokenType.Error, candidate, start);
            }
        }

        while (_position < _text.Length)
        {
            var character = _text[_position];
            if (char.IsWhiteSpace(character) || character is '(' or ')' or ',' or ':' or '+' or '-' or '*' or '/' or '&' or '=' or '<' or '>')
            {
                break;
            }

            _position++;
        }

        return new FormulaToken(FormulaTokenType.Error, _text[start.._position], start);
    }

    private FormulaToken ReadIdentifier()
    {
        var start = _position;
        while (_position < _text.Length)
        {
            var character = _text[_position];
            if (char.IsAsciiLetterOrDigit(character) || character is '$' or '_' or '.')
            {
                _position++;
                continue;
            }

            break;
        }

        return new FormulaToken(FormulaTokenType.Identifier, _text[start.._position], start);
    }
}

internal sealed class FormulaParser
{
    private readonly List<FormulaToken> _tokens;
    private int _position;

    public FormulaParser(string text) => _tokens = new FormulaTokenizer(text).Tokenize();

    public FormulaNode Parse()
    {
        var expression = ParseExpression();
        if (Current.Type != FormulaTokenType.End)
        {
            throw new FormulaParseException(SpreadsheetErrors.Value);
        }

        return expression;
    }

    private FormulaToken Current => _tokens[_position];

    private FormulaToken Advance()
    {
        var token = _tokens[_position];
        if (_position < _tokens.Count - 1)
        {
            _position++;
        }

        return token;
    }

    private bool Match(FormulaTokenType type, string? text = null)
    {
        if (Current.Type != type || (text is not null && !string.Equals(Current.Text, text, StringComparison.Ordinal)))
        {
            return false;
        }

        Advance();
        return true;
    }

    private FormulaToken Expect(FormulaTokenType type)
    {
        if (Current.Type != type)
        {
            throw new FormulaParseException(SpreadsheetErrors.Value);
        }

        return Advance();
    }

    private FormulaNode ParseExpression() => ParseComparison();

    private FormulaNode ParseComparison()
    {
        var left = ParseConcat();
        while (Current.Type == FormulaTokenType.Operator &&
               Current.Text is "=" or "<>" or "<" or "<=" or ">" or ">=")
        {
            var operation = Advance().Text;
            left = new BinaryNode(operation, left, ParseConcat());
        }

        return left;
    }

    private FormulaNode ParseConcat()
    {
        var left = ParseAdditive();
        while (Current.Type == FormulaTokenType.Operator && Current.Text == "&")
        {
            Advance();
            left = new BinaryNode("&", left, ParseAdditive());
        }

        return left;
    }

    private FormulaNode ParseAdditive()
    {
        var left = ParseMultiplicative();
        while (Current.Type == FormulaTokenType.Operator && Current.Text is "+" or "-")
        {
            var operation = Advance().Text;
            left = new BinaryNode(operation, left, ParseMultiplicative());
        }

        return left;
    }

    private FormulaNode ParseMultiplicative()
    {
        var left = ParseUnary();
        while (Current.Type == FormulaTokenType.Operator && Current.Text is "*" or "/")
        {
            var operation = Advance().Text;
            left = new BinaryNode(operation, left, ParseUnary());
        }

        return left;
    }

    private FormulaNode ParseUnary()
    {
        if (Current.Type == FormulaTokenType.Operator && Current.Text is "-" or "+")
        {
            var operation = Advance().Text;
            return new UnaryNode(operation, ParseUnary());
        }

        return ParsePower();
    }

    private FormulaNode ParsePower()
    {
        var left = ParsePostfix();
        while (Current.Type == FormulaTokenType.Operator && Current.Text == "^")
        {
            Advance();
            left = new BinaryNode("^", left, ParseUnary());
        }

        return left;
    }

    private FormulaNode ParsePostfix()
    {
        var node = ParsePrimary();
        while (Current.Type == FormulaTokenType.Operator && Current.Text == "%")
        {
            Advance();
            node = new PercentNode(node);
        }

        return node;
    }

    private FormulaNode ParsePrimary()
    {
        var token = Current;
        switch (token.Type)
        {
            case FormulaTokenType.Number:
                Advance();
                return new NumberNode(double.Parse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture));
            case FormulaTokenType.Text:
                Advance();
                return new TextNode(token.Text);
            case FormulaTokenType.Error:
                Advance();
                return new ErrorNode(token.Text);
            case FormulaTokenType.LeftParenthesis:
                Advance();
                var expression = ParseExpression();
                Expect(FormulaTokenType.RightParenthesis);
                return expression;
            case FormulaTokenType.Identifier:
                return ParseIdentifier();
            default:
                throw new FormulaParseException(SpreadsheetErrors.Value);
        }
    }

    private FormulaNode ParseIdentifier()
    {
        var token = Expect(FormulaTokenType.Identifier);
        if (Current.Type == FormulaTokenType.LeftParenthesis)
        {
            Advance();
            var arguments = new List<FormulaNode>();
            if (Current.Type != FormulaTokenType.RightParenthesis)
            {
                while (true)
                {
                    if (Current.Type is FormulaTokenType.Comma or FormulaTokenType.RightParenthesis)
                    {
                        arguments.Add(new EmptyNode());
                    }
                    else
                    {
                        arguments.Add(ParseExpression());
                    }

                    if (Match(FormulaTokenType.Comma))
                    {
                        continue;
                    }

                    break;
                }
            }

            Expect(FormulaTokenType.RightParenthesis);
            return new FunctionNode(token.Text, arguments);
        }

        if (string.Equals(token.Text, "TRUE", StringComparison.OrdinalIgnoreCase))
        {
            return new BooleanNode(true);
        }

        if (string.Equals(token.Text, "FALSE", StringComparison.OrdinalIgnoreCase))
        {
            return new BooleanNode(false);
        }

        if (!SpreadsheetReference.TryParse(token.Text, out var row, out var column))
        {
            if (Current.Type == FormulaTokenType.Colon)
            {
                throw new FormulaParseException(SpreadsheetErrors.Reference);
            }

            return new ErrorNode(SpreadsheetErrors.Name);
        }

        if (Match(FormulaTokenType.Colon))
        {
            if (Current.Type != FormulaTokenType.Identifier ||
                !SpreadsheetReference.TryParse(Current.Text, out var endRow, out var endColumn))
            {
                throw new FormulaParseException(SpreadsheetErrors.Reference);
            }

            Advance();
            return new RangeNode(row, column, endRow, endColumn);
        }

        return new CellNode(row, column);
    }
}

internal sealed class NumberNode : FormulaNode
{
    private readonly double _value;

    public NumberNode(double value) => _value = value;

    public override object? Evaluate(FormulaEvaluator evaluator) => _value;
}

internal sealed class TextNode : FormulaNode
{
    private readonly string _value;

    public TextNode(string value) => _value = value;

    public override object? Evaluate(FormulaEvaluator evaluator) => _value;
}

internal sealed class BooleanNode : FormulaNode
{
    private readonly bool _value;

    public BooleanNode(bool value) => _value = value;

    public override object? Evaluate(FormulaEvaluator evaluator) => _value;
}

internal sealed class EmptyNode : FormulaNode
{
    public override object? Evaluate(FormulaEvaluator evaluator) => null;
}

internal sealed class ErrorNode : FormulaNode
{
    private readonly string _error;

    public ErrorNode(string error) => _error = error;

    public override object? Evaluate(FormulaEvaluator evaluator) => _error;
}

internal sealed class CellNode : FormulaNode
{
    private readonly int _row;
    private readonly int _column;

    public CellNode(int row, int column)
    {
        _row = row;
        _column = column;
    }

    public override object? Evaluate(FormulaEvaluator evaluator) => evaluator.GetCell(_row, _column);
}

internal sealed class RangeNode : FormulaNode
{
    private readonly int _startRow;
    private readonly int _startColumn;
    private readonly int _endRow;
    private readonly int _endColumn;

    public RangeNode(int startRow, int startColumn, int endRow, int endColumn)
    {
        _startRow = startRow;
        _startColumn = startColumn;
        _endRow = endRow;
        _endColumn = endColumn;
    }

    public override object? Evaluate(FormulaEvaluator evaluator)
    {
        if (_startRow > _endRow || _startColumn > _endColumn)
        {
            return SpreadsheetErrors.Reference;
        }

        var values = new List<object?>((_endRow - _startRow + 1) * (_endColumn - _startColumn + 1));
        for (var row = _startRow; row <= _endRow; row++)
        {
            for (var column = _startColumn; column <= _endColumn; column++)
            {
                values.Add(evaluator.GetCell(row, column));
            }
        }

        return new RangeValue(values);
    }
}

internal sealed class UnaryNode : FormulaNode
{
    private readonly string _operation;
    private readonly FormulaNode _operand;

    public UnaryNode(string operation, FormulaNode operand)
    {
        _operation = operation;
        _operand = operand;
    }

    public override object? Evaluate(FormulaEvaluator evaluator)
    {
        var value = _operand.Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(value))
        {
            return value;
        }

        if (!SpreadsheetFormula.TryToNumber(value, out var number))
        {
            return SpreadsheetErrors.Value;
        }

        return _operation == "-" ? -number : number;
    }
}

internal sealed class PercentNode : FormulaNode
{
    private readonly FormulaNode _operand;

    public PercentNode(FormulaNode operand) => _operand = operand;

    public override object? Evaluate(FormulaEvaluator evaluator)
    {
        var value = _operand.Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(value))
        {
            return value;
        }

        return SpreadsheetFormula.TryToNumber(value, out var number)
            ? number / 100d
            : SpreadsheetErrors.Value;
    }
}

internal sealed class BinaryNode : FormulaNode
{
    private readonly string _operation;
    private readonly FormulaNode _left;
    private readonly FormulaNode _right;

    public BinaryNode(string operation, FormulaNode left, FormulaNode right)
    {
        _operation = operation;
        _left = left;
        _right = right;
    }

    public override object? Evaluate(FormulaEvaluator evaluator)
    {
        var left = _left.Evaluate(evaluator);
        var right = _right.Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(left))
        {
            return left;
        }

        if (SpreadsheetFormula.IsError(right))
        {
            return right;
        }

        if (left is RangeValue || right is RangeValue)
        {
            return SpreadsheetErrors.Value;
        }

        if (_operation == "&")
        {
            return SpreadsheetFormula.ToText(left) + SpreadsheetFormula.ToText(right);
        }

        if (_operation is "=" or "<>" or "<" or "<=" or ">" or ">=")
        {
            return Compare(_operation, left, right);
        }

        if (!SpreadsheetFormula.TryToNumber(left, out var leftNumber) ||
            !SpreadsheetFormula.TryToNumber(right, out var rightNumber))
        {
            return SpreadsheetErrors.Value;
        }

        return _operation switch
        {
            "+" => leftNumber + rightNumber,
            "-" => leftNumber - rightNumber,
            "*" => leftNumber * rightNumber,
            "/" => rightNumber == 0 ? SpreadsheetErrors.DivideByZero : leftNumber / rightNumber,
            "^" => double.IsFinite(Math.Pow(leftNumber, rightNumber))
                ? Math.Pow(leftNumber, rightNumber)
                : SpreadsheetErrors.Value,
            _ => SpreadsheetErrors.Value,
        };
    }

    private static object Compare(string operation, object? left, object? right)
    {
        var leftIsNumber = SpreadsheetFormula.TryToNumber(left, out var leftNumber);
        var rightIsNumber = SpreadsheetFormula.TryToNumber(right, out var rightNumber);
        var comparable = leftIsNumber && rightIsNumber;
        if (comparable)
        {
            return operation switch
            {
                "=" => leftNumber == rightNumber,
                "<>" => leftNumber != rightNumber,
                "<" => leftNumber < rightNumber,
                "<=" => leftNumber <= rightNumber,
                ">" => leftNumber > rightNumber,
                _ => leftNumber >= rightNumber,
            };
        }

        var leftText = SpreadsheetFormula.ToText(left);
        var rightText = SpreadsheetFormula.ToText(right);
        var comparison = string.Compare(leftText, rightText, StringComparison.OrdinalIgnoreCase);
        return operation switch
        {
            "=" => comparison == 0,
            "<>" => comparison != 0,
            "<" => comparison < 0,
            "<=" => comparison <= 0,
            ">" => comparison > 0,
            _ => comparison >= 0,
        };
    }
}

internal sealed class FunctionNode : FormulaNode
{
    private readonly string _name;
    private readonly IReadOnlyList<FormulaNode> _arguments;

    public FunctionNode(string name, IReadOnlyList<FormulaNode> arguments)
    {
        _name = name.ToUpperInvariant();
        _arguments = arguments;
    }

    public override object? Evaluate(FormulaEvaluator evaluator)
    {
        switch (_name)
        {
            case "IF":
                return EvaluateIf(evaluator);
            case "IFERROR":
                return EvaluateIfError(evaluator);
            case "AND":
                return EvaluateLogical(evaluator, true);
            case "OR":
                return EvaluateLogical(evaluator, false);
            case "SUM":
                return Aggregate(evaluator, AggregateKind.Sum);
            case "AVERAGE":
                return Aggregate(evaluator, AggregateKind.Average);
            case "MIN":
                return Aggregate(evaluator, AggregateKind.Min);
            case "MAX":
                return Aggregate(evaluator, AggregateKind.Max);
            case "COUNT":
                return Aggregate(evaluator, AggregateKind.Count);
            case "COUNTA":
                return Aggregate(evaluator, AggregateKind.CountA);
            case "ABS":
                return UnaryFunction(evaluator, Math.Abs);
            case "ROUND":
                return Round(evaluator);
            case "CONCAT":
            case "CONCATENATE":
                return Concat(evaluator);
            default:
                return SpreadsheetErrors.Name;
        }
    }

    private object? EvaluateIf(FormulaEvaluator evaluator)
    {
        if (_arguments.Count == 0)
        {
            return SpreadsheetErrors.Value;
        }

        var condition = _arguments[0].Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(condition))
        {
            return condition;
        }

        if (!TryTruthy(condition, out var truthy))
        {
            return SpreadsheetErrors.Value;
        }

        if (truthy)
        {
            return _arguments.Count > 1 ? _arguments[1].Evaluate(evaluator) : true;
        }

        return _arguments.Count > 2 ? _arguments[2].Evaluate(evaluator) : false;
    }

    private object? EvaluateIfError(FormulaEvaluator evaluator)
    {
        if (_arguments.Count == 0)
        {
            return SpreadsheetErrors.Value;
        }

        var value = _arguments[0].Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(value))
        {
            return _arguments.Count > 1 ? _arguments[1].Evaluate(evaluator) : SpreadsheetErrors.NotAvailable;
        }

        return value;
    }

    private object? EvaluateLogical(FormulaEvaluator evaluator, bool and)
    {
        if (_arguments.Count == 0)
        {
            return SpreadsheetErrors.Value;
        }

        foreach (var argument in _arguments)
        {
            var value = argument.Evaluate(evaluator);
            if (SpreadsheetFormula.IsError(value))
            {
                return value;
            }

            if (value is RangeValue range)
            {
                foreach (var item in range.Values)
                {
                    if (SpreadsheetFormula.IsError(item))
                    {
                        return item;
                    }

                    if (!TryTruthy(item, out var itemTruthy))
                    {
                        return SpreadsheetErrors.Value;
                    }

                    if (and && !itemTruthy)
                    {
                        return false;
                    }

                    if (!and && itemTruthy)
                    {
                        return true;
                    }
                }

                continue;
            }

            if (!TryTruthy(value, out var truthy))
            {
                return SpreadsheetErrors.Value;
            }

            if (and && !truthy)
            {
                return false;
            }

            if (!and && truthy)
            {
                return true;
            }
        }

        return and;
    }

    private object? Aggregate(FormulaEvaluator evaluator, AggregateKind kind)
    {
        var numbers = new List<double>();
        var nonEmpty = 0;
        var values = Flatten(evaluator, out var error);
        if (error is not null)
        {
            return error;
        }

        foreach (var value in values)
        {
            if (SpreadsheetFormula.IsError(value))
            {
                return value;
            }

            if (value is null || (value is string text && text.Length == 0))
            {
                continue;
            }

            nonEmpty++;
            if (SpreadsheetFormula.TryToNumber(value, out var number))
            {
                numbers.Add(number);
            }
        }

        return kind switch
        {
            AggregateKind.Sum => numbers.Sum(),
            AggregateKind.Average => numbers.Count == 0
                ? SpreadsheetErrors.DivideByZero
                : numbers.Average(),
            AggregateKind.Min => numbers.Count == 0 ? 0d : numbers.Min(),
            AggregateKind.Max => numbers.Count == 0 ? 0d : numbers.Max(),
            AggregateKind.Count => (double)numbers.Count,
            _ => (double)nonEmpty,
        };
    }

    private object? UnaryFunction(FormulaEvaluator evaluator, Func<double, double> function)
    {
        if (_arguments.Count == 0)
        {
            return SpreadsheetErrors.Value;
        }

        var value = _arguments[0].Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(value))
        {
            return value;
        }

        return SpreadsheetFormula.TryToNumber(value, out var number)
            ? function(number)
            : SpreadsheetErrors.Value;
    }

    private object? Round(FormulaEvaluator evaluator)
    {
        if (_arguments.Count == 0)
        {
            return SpreadsheetErrors.Value;
        }

        var value = _arguments[0].Evaluate(evaluator);
        if (SpreadsheetFormula.IsError(value))
        {
            return value;
        }

        if (!SpreadsheetFormula.TryToNumber(value, out var number))
        {
            return SpreadsheetErrors.Value;
        }

        var digits = 0;
        if (_arguments.Count > 1)
        {
            var digitsValue = _arguments[1].Evaluate(evaluator);
            if (SpreadsheetFormula.IsError(digitsValue))
            {
                return digitsValue;
            }

            if (!SpreadsheetFormula.TryToNumber(digitsValue, out var rawDigits))
            {
                return SpreadsheetErrors.Value;
            }

            digits = (int)Math.Truncate(Math.Clamp(rawDigits, -15, 15));
        }

        return Math.Round(number, digits, MidpointRounding.AwayFromZero);
    }

    private object? Concat(FormulaEvaluator evaluator)
    {
        var builder = new StringBuilder();
        var values = Flatten(evaluator, out var error);
        if (error is not null)
        {
            return error;
        }

        foreach (var value in values)
        {
            if (SpreadsheetFormula.IsError(value))
            {
                return value;
            }

            builder.Append(SpreadsheetFormula.ToText(value));
        }

        return builder.ToString();
    }

    private IEnumerable<object?> Flatten(FormulaEvaluator evaluator, out object? error)
    {
        error = null;
        var values = new List<object?>();
        foreach (var argument in _arguments)
        {
            var value = argument.Evaluate(evaluator);
            if (SpreadsheetFormula.IsError(value))
            {
                error = value;
                return values;
            }

            if (value is RangeValue range)
            {
                foreach (var item in range.Values)
                {
                    if (SpreadsheetFormula.IsError(item))
                    {
                        error = item;
                        return values;
                    }

                    values.Add(item);
                }

                continue;
            }

            values.Add(value);
        }

        return values;
    }

    private static bool TryTruthy(object? value, out bool truthy)
    {
        switch (value)
        {
            case null:
                truthy = false;
                return true;
            case bool flag:
                truthy = flag;
                return true;
            case string text when bool.TryParse(text, out var parsed):
                truthy = parsed;
                return true;
            default:
                if (SpreadsheetFormula.TryToNumber(value, out var number))
                {
                    truthy = number != 0;
                    return true;
                }

                truthy = false;
                return false;
        }
    }

    private enum AggregateKind
    {
        Sum,
        Average,
        Min,
        Max,
        Count,
        CountA,
    }
}
