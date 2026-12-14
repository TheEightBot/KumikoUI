using KumikoUI.Core.Input;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Reading tab-separated clipboard text (#350).</summary>
public class KumikoTsvParserTests
{
    private static string Show(string? text) =>
        string.Join("|", KumikoTsvParser.Parse(text).Select(row => string.Join(",", row.Select(f => $"[{f}]"))));

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("a", "[a]")]
    [InlineData("a\tb", "[a],[b]")]
    [InlineData("a\tb\r\nc\td\r\n", "[a],[b]|[c],[d]")]
    [InlineData("a\nb", "[a]|[b]")]
    [InlineData("a\rb\r", "[a]|[b]")]
    [InlineData("\r\n", "[]")]
    [InlineData("a\n\n", "[a]|[]")]
    [InlineData("a\t", "[a],[]")]
    [InlineData("a\t\r\nb", "[a],[]|[b]")]
    [InlineData("\t\t", "[],[],[]")]
    [InlineData("\"a\tb\"\tc", "[a\tb],[c]")]
    [InlineData("\"a\r\nb\"\r\nc", "[a\r\nb]|[c]")]
    [InlineData("\"say \"\"hi\"\"\"", "[say \"hi\"]")]
    [InlineData("\"\"", "[]")]
    [InlineData("5\" pipe\tx", "[5\" pipe],[x]")]
    [InlineData("\"open\tx", "[\"open],[x]")]
    [InlineData("\"a\"b\tc", "[\"a\"b],[c]")]
    public void Parse_SplitsRowsAndFields(string? text, string expected) => Assert.Equal(expected, Show(text));

    [Fact]
    public void Parse_ReadsWhatTheFormatterWrites()
    {
        string[] fields = { "", "plain", "a\tb", "a\nb", "a\r\nb", "\"", "\"\"", "\"a\"", "a\"b", " x ", "\t", "\r" };
        var random = new Random(350);
        for (int round = 0; round < 500; round++)
        {
            int width = random.Next(1, 5);
            var rows = Enumerable.Range(0, random.Next(1, 5))
                .Select(_ => Enumerable.Range(0, width).Select(_ => fields[random.Next(fields.Length)]).ToArray()).ToArray();
            string text = string.Concat(rows.Select(r => string.Join('\t', r.Select(KumikoTsvFormatter.EscapeField)) + KumikoTsvFormatter.RowSeparator));
            Assert.Equal(rows, KumikoTsvParser.Parse(text));
        }
    }
}
