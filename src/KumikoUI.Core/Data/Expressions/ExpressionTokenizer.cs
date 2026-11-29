using System.Globalization;
using System.Text;

namespace KumikoUI.Core.Data.Expressions;

/// <summary>The kinds of token a column expression is made of.</summary>
internal enum TokenKind
{
    End,
    Number,
    String,
    Identifier,     // a name, or a [bracketed] path
    True,
    False,
    Null,
    Dot,
    OpenParen,
    CloseParen,
    Plus,
    Minus,
    Star,
    Slash,
    Percent,
    Question,
    Colon,
    Coalesce,       // ??
    Equal,          // == or =
    NotEqual,       // != or <>
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual,
    And,            // && or and
    Or,             // || or or
    Not,            // ! or not
}

/// <summary>One token: its kind, its text or literal value, and where it starts.</summary>
internal readonly record struct Token(TokenKind Kind, int Position, string? Text = null, object? Value = null, bool Bracketed = false);

/// <summary>
/// Splits a column expression into tokens. Numbers are invariant-culture literals: integers become
/// <see cref="int"/>, <see cref="long"/> or <see cref="decimal"/> (the smallest that holds them), numbers with a
/// fraction become <see cref="decimal"/>, and numbers with an exponent become <see cref="double"/>. Strings are
/// quoted with <c>'</c> or <c>"</c> and support the escapes <c>\\</c>, <c>\'</c>, <c>\"</c>, <c>\n</c>, <c>\r</c> and
/// <c>\t</c>. The keywords <c>and</c>, <c>or</c>, <c>not</c>, <c>true</c>, <c>false</c> and <c>null</c> ignore case.
/// </summary>
internal static class ExpressionTokenizer
{
    public static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (true)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i >= text.Length)
            {
                tokens.Add(new Token(TokenKind.End, text.Length));
                return tokens;
            }

            int start = i;
            char c = text[i];
            char next = i + 1 < text.Length ? text[i + 1] : '\0';
            if (char.IsDigit(c))
            {
                tokens.Add(ReadNumber(text, ref i));
                continue;
            }
            if (c is '\'' or '"')
            {
                tokens.Add(ReadString(text, ref i));
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                string word = text[start..i];
                tokens.Add(word.ToLowerInvariant() switch
                {
                    "true" => new Token(TokenKind.True, start, word),
                    "false" => new Token(TokenKind.False, start, word),
                    "null" => new Token(TokenKind.Null, start, word),
                    "and" => new Token(TokenKind.And, start, word),
                    "or" => new Token(TokenKind.Or, start, word),
                    "not" => new Token(TokenKind.Not, start, word),
                    _ => new Token(TokenKind.Identifier, start, word),
                });
                continue;
            }
            if (c == '[')
            {
                int close = text.IndexOf(']', i + 1);
                if (close < 0) throw new KumikoExpressionException("Missing ']'", text, start);
                string path = text[(i + 1)..close].Trim();
                if (path.Length == 0) throw new KumikoExpressionException("Empty property name in brackets", text, start);
                tokens.Add(new Token(TokenKind.Identifier, start, path, Bracketed: true));
                i = close + 1;
                continue;
            }

            (TokenKind kind, int length) = (c, next) switch
            {
                ('?', '?') => (TokenKind.Coalesce, 2),
                ('=', '=') => (TokenKind.Equal, 2),
                ('!', '=') => (TokenKind.NotEqual, 2),
                ('<', '>') => (TokenKind.NotEqual, 2),
                ('<', '=') => (TokenKind.LessOrEqual, 2),
                ('>', '=') => (TokenKind.GreaterOrEqual, 2),
                ('&', '&') => (TokenKind.And, 2),
                ('|', '|') => (TokenKind.Or, 2),
                ('=', _) => (TokenKind.Equal, 1),
                ('<', _) => (TokenKind.Less, 1),
                ('>', _) => (TokenKind.Greater, 1),
                ('!', _) => (TokenKind.Not, 1),
                ('?', _) => (TokenKind.Question, 1),
                (':', _) => (TokenKind.Colon, 1),
                ('.', _) => (TokenKind.Dot, 1),
                ('(', _) => (TokenKind.OpenParen, 1),
                (')', _) => (TokenKind.CloseParen, 1),
                ('+', _) => (TokenKind.Plus, 1),
                ('-', _) => (TokenKind.Minus, 1),
                ('*', _) => (TokenKind.Star, 1),
                ('/', _) => (TokenKind.Slash, 1),
                ('%', _) => (TokenKind.Percent, 1),
                _ => throw new KumikoExpressionException($"Unexpected character '{c}'", text, start),
            };
            tokens.Add(new Token(kind, start, text.Substring(start, length)));
            i += length;
        }
    }

    private static Token ReadNumber(string text, ref int i)
    {
        int start = i;
        while (i < text.Length && char.IsDigit(text[i])) i++;
        bool fraction = false, exponent = false;
        if (i + 1 < text.Length && text[i] == '.' && char.IsDigit(text[i + 1]))
        {
            fraction = true;
            i++;
            while (i < text.Length && char.IsDigit(text[i])) i++;
        }
        if (i < text.Length && text[i] is 'e' or 'E')
        {
            int mark = i;
            i++;
            if (i < text.Length && text[i] is '+' or '-') i++;
            if (i < text.Length && char.IsDigit(text[i]))
            {
                exponent = true;
                while (i < text.Length && char.IsDigit(text[i])) i++;
            }
            else
            {
                i = mark; // not an exponent: "2e" is a number followed by a name
            }
        }
        if (i < text.Length && (char.IsLetter(text[i]) || text[i] == '_'))
            throw new KumikoExpressionException("Invalid number", text, start);

        string literal = text[start..i];
        var invariant = CultureInfo.InvariantCulture;
        object value;
        if (exponent)
        {
            value = double.Parse(literal, NumberStyles.Float, invariant);
        }
        else if (fraction)
        {
            if (!decimal.TryParse(literal, NumberStyles.Number, invariant, out var d))
                throw new KumikoExpressionException("Number out of range", text, start);
            value = d;
        }
        else if (int.TryParse(literal, NumberStyles.None, invariant, out int n))
        {
            value = n;
        }
        else if (long.TryParse(literal, NumberStyles.None, invariant, out long l))
        {
            value = l;
        }
        else if (decimal.TryParse(literal, NumberStyles.None, invariant, out var big))
        {
            value = big;
        }
        else
        {
            throw new KumikoExpressionException("Number out of range", text, start);
        }
        return new Token(TokenKind.Number, start, literal, value);
    }

    private static Token ReadString(string text, ref int i)
    {
        int start = i;
        char quote = text[i++];
        var sb = new StringBuilder();
        while (true)
        {
            if (i >= text.Length) throw new KumikoExpressionException("Unterminated string", text, start);
            char c = text[i++];
            if (c == quote) break;
            if (c != '\\')
            {
                sb.Append(c);
                continue;
            }
            if (i >= text.Length) throw new KumikoExpressionException("Unterminated string", text, start);
            char escaped = text[i++];
            sb.Append(escaped switch
            {
                '\\' => '\\',
                '\'' => '\'',
                '"' => '"',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => throw new KumikoExpressionException($"Unknown escape '\\{escaped}'", text, i - 2),
            });
        }
        return new Token(TokenKind.String, start, text[start..i], sb.ToString());
    }
}
