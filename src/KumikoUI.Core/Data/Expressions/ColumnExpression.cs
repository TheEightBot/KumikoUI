namespace KumikoUI.Core.Data.Expressions;

/// <summary>
/// A parsed column expression (<see cref="Models.KumikoColumn.Expression"/>): a tree of nodes evaluated by walking it,
/// without <c>System.Linq.Expressions</c>, <c>Reflection.Emit</c> or any other runtime code generation, so it works
/// under Native AOT and full trimming. Property reads go through <see cref="KumikoAccessorRegistry"/>. Safe to
/// evaluate from several threads at once.
/// </summary>
/// <remarks>
/// Grammar, lowest precedence first:
/// <code>
/// expression  := coalesce ( '?' expression ':' expression )?
/// coalesce    := or ( '??' coalesce )?
/// or          := and ( ( '||' | 'or' ) and )*
/// and         := equality ( ( '&amp;&amp;' | 'and' ) equality )*
/// equality    := relational ( ( '==' | '=' | '!=' | '&lt;&gt;' ) relational )*
/// relational  := additive ( ( '&lt;' | '&lt;=' | '&gt;' | '&gt;=' ) additive )*
/// additive    := multiplicative ( ( '+' | '-' ) multiplicative )*
/// multiplicative := unary ( ( '*' | '/' | '%' ) unary )*
/// unary       := ( '-' | '+' | '!' | 'not' ) unary | primary
/// primary     := number | string | 'true' | 'false' | 'null' | path | '(' expression ')'
/// path        := name ( '.' name )* | '[' text ']'
/// </code>
/// </remarks>
internal sealed class ColumnExpression
{
    /// <summary>Nesting deeper than this is refused rather than risking a stack overflow when parsing or evaluating.</summary>
    internal const int MaxDepth = 256;

    /// <summary>Expressions longer than this many tokens are refused.</summary>
    internal const int MaxTokens = 4096;

    private readonly ExpressionNode _root;

    private ColumnExpression(string text, ExpressionNode root, string[] paths)
    {
        Text = text;
        _root = root;
        Paths = paths;
    }

    /// <summary>The expression text.</summary>
    public string Text { get; }

    /// <summary>The distinct property paths the expression reads, in order of first use.</summary>
    public string[] Paths { get; }

    /// <summary>Parses <paramref name="text"/>; throws <see cref="KumikoExpressionException"/> with the position of the first error.</summary>
    public static ColumnExpression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var tokens = ExpressionTokenizer.Tokenize(text);
        if (tokens.Count > MaxTokens) throw new KumikoExpressionException("The expression is too long", text, tokens[MaxTokens].Position);
        var parser = new Parser(text, tokens);
        var root = parser.ParseAll();
        return new ColumnExpression(text, root, parser.Paths.ToArray());
    }

    /// <summary>Evaluates the expression for <paramref name="item"/>; on failure returns null with the reason in <paramref name="error"/>.</summary>
    public object? Evaluate(object item, out string? error)
    {
        error = null;
        var value = _root.Evaluate(item, ref error);
        return error != null ? null : value;
    }

    private sealed class Parser(string text, List<Token> tokens)
    {
        private int _index;
        private int _depth;

        public List<string> Paths { get; } = new();

        private Token Current => tokens[_index];

        public ExpressionNode ParseAll()
        {
            if (Current.Kind == TokenKind.End) throw Error("The expression is empty", Current);
            var node = ParseExpression();
            if (Current.Kind != TokenKind.End) throw Error($"Unexpected '{Current.Text}'", Current);
            return node;
        }

        private KumikoExpressionException Error(string message, Token at) => new(message, text, at.Position);

        private Token Take() => tokens[_index++];

        private bool Accept(TokenKind kind)
        {
            if (Current.Kind != kind) return false;
            _index++;
            return true;
        }

        private void Enter()
        {
            if (++_depth > MaxDepth) throw Error("The expression is nested too deeply", Current);
        }

        /// <summary>Sets the depth of <paramref name="node"/> from its children, refusing a tree too deep to evaluate safely.</summary>
        private ExpressionNode Node(ExpressionNode node, Token at, params ExpressionNode[] children)
        {
            int depth = 0;
            foreach (var child in children) depth = Math.Max(depth, child.Depth);
            node.Depth = depth + 1;
            if (node.Depth > MaxDepth) throw Error("The expression is nested too deeply", at);
            return node;
        }

        private ExpressionNode ParseExpression()
        {
            Enter();
            var condition = ParseCoalesce();
            if (Accept(TokenKind.Question))
            {
                var whenTrue = ParseExpression();
                if (!Accept(TokenKind.Colon)) throw Error("Expected ':' of '?:'", Current);
                var whenFalse = ParseExpression();
                condition = Node(new ConditionalNode(condition, whenTrue, whenFalse), Current, condition, whenTrue, whenFalse);
            }
            _depth--;
            return condition;
        }

        private ExpressionNode ParseCoalesce()
        {
            var left = ParseOr();
            if (!Accept(TokenKind.Coalesce)) return left;
            Enter();
            var right = ParseCoalesce();
            _depth--;
            return Node(new CoalesceNode(left, right), Current, left, right);
        }

        private ExpressionNode ParseOr()
        {
            var left = ParseAnd();
            while (Current.Kind == TokenKind.Or)
            {
                var op = Take();
                var right = ParseAnd();
                left = Node(new LogicalNode(isAnd: false, left, right), op, left, right);
            }
            return left;
        }

        private ExpressionNode ParseAnd()
        {
            var left = ParseEquality();
            while (Current.Kind == TokenKind.And)
            {
                var op = Take();
                var right = ParseEquality();
                left = Node(new LogicalNode(isAnd: true, left, right), op, left, right);
            }
            return left;
        }

        private ExpressionNode ParseEquality() =>
            ParseBinary(ParseRelational, TokenKind.Equal, TokenKind.NotEqual);

        private ExpressionNode ParseRelational() =>
            ParseBinary(ParseAdditive, TokenKind.Less, TokenKind.LessOrEqual, TokenKind.Greater, TokenKind.GreaterOrEqual);

        private ExpressionNode ParseAdditive() =>
            ParseBinary(ParseMultiplicative, TokenKind.Plus, TokenKind.Minus);

        private ExpressionNode ParseMultiplicative() =>
            ParseBinary(ParseUnary, TokenKind.Star, TokenKind.Slash, TokenKind.Percent);

        private ExpressionNode ParseBinary(Func<ExpressionNode> operand, params TokenKind[] operators)
        {
            var left = operand();
            while (Array.IndexOf(operators, Current.Kind) >= 0)
            {
                var op = Take();
                var right = operand();
                left = Node(new BinaryNode(op.Kind, op.Text!, left, right), op, left, right);
            }
            return left;
        }

        private ExpressionNode ParseUnary()
        {
            if (Current.Kind is TokenKind.Minus or TokenKind.Plus or TokenKind.Not)
            {
                var op = Take();
                Enter();
                var operand = ParseUnary();
                _depth--;
                // Fold a negative literal, so "-5" is a constant like "5".
                if (op.Kind == TokenKind.Minus && operand is LiteralNode { Value: int or long or decimal or double } literal)
                {
                    string? ignored = null;
                    return new LiteralNode(ExpressionOperations.Negate(literal.Value, ref ignored));
                }
                return Node(new UnaryNode(op.Kind, operand), op, operand);
            }
            return ParsePrimary();
        }

        private ExpressionNode ParsePrimary()
        {
            var token = Current;
            switch (token.Kind)
            {
                case TokenKind.Number:
                case TokenKind.String:
                    _index++;
                    return new LiteralNode(token.Value);
                case TokenKind.True:
                    _index++;
                    return new LiteralNode(ExpressionOperations.Box(true));
                case TokenKind.False:
                    _index++;
                    return new LiteralNode(ExpressionOperations.Box(false));
                case TokenKind.Null:
                    _index++;
                    return new LiteralNode(null);
                case TokenKind.OpenParen:
                {
                    _index++;
                    var inner = ParseExpression();
                    if (!Accept(TokenKind.CloseParen)) throw Error("Expected ')'", Current);
                    return inner;
                }
                case TokenKind.Identifier:
                    return ParsePath();
                case TokenKind.End:
                    throw Error("Unexpected end of the expression", token);
                default:
                    throw Error($"Unexpected '{token.Text}'", token);
            }
        }

        private PropertyNode ParsePath()
        {
            var first = Take();
            string path = first.Text!;
            if (!first.Bracketed)
            {
                while (Current.Kind == TokenKind.Dot)
                {
                    _index++;
                    var segment = Current;
                    // A keyword after a dot is a property name ("Item.Not" is unusual but legal).
                    if (segment.Kind is not (TokenKind.Identifier or TokenKind.True or TokenKind.False or TokenKind.Null
                            or TokenKind.And or TokenKind.Or or TokenKind.Not) || segment.Bracketed)
                        throw Error("Expected a property name after '.'", segment);
                    _index++;
                    path += "." + segment.Text;
                }
            }
            else
            {
                if (path.Split('.').Any(s => s.Trim().Length == 0)) throw Error("Invalid property path in brackets", first);
                path = string.Join('.', path.Split('.').Select(s => s.Trim()));
            }
            if (Current.Kind == TokenKind.OpenParen)
                throw Error("Method calls are not supported", Current);
            if (!Paths.Contains(path, StringComparer.Ordinal)) Paths.Add(path);
            return new PropertyNode(path);
        }
    }
}
