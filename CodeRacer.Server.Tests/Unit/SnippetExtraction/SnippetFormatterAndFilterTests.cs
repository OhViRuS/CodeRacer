using CodeRacer.Server.Services.SnippetExtraction;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

public class DedentSnippetFormatterTests
{
    private readonly DedentSnippetFormatter _formatter = new();

    [Fact]
    public void Format_RemovesTheFirstLinesIndentationFromEveryLine()
    {
        var code = "    int One()\n    {\n        return 1;\n    }";

        Assert.Equal("int One()\n{\n    return 1;\n}", _formatter.Format(code));
    }

    [Fact]
    public void Format_LeavesLessIndentedLinesAlone()
    {
        var code = "        first();\n    second();";

        Assert.Equal("first();\n    second();", _formatter.Format(code));
    }

    [Fact]
    public void Format_NormalizesLineEndingsAndTrimsTheEnds()
    {
        var code = "  a();\r\n  b();\r\n\r\n";

        Assert.Equal("a();\nb();", _formatter.Format(code));
    }

    [Fact]
    public void Format_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => _formatter.Format(null!));
    }
}

public class LineCountSnippetFilterTests
{
    private readonly LineCountSnippetFilter _filter = new();

    private static string LinesOf(int count) =>
        string.Join("\n", Enumerable.Range(1, count).Select(index => $"line{index}();"));

    [Theory]
    [InlineData(LineCountSnippetFilter.MinLineCount, true)]
    [InlineData(LineCountSnippetFilter.MaxLineCount, true)]
    [InlineData(LineCountSnippetFilter.MinLineCount - 1, false)]
    [InlineData(LineCountSnippetFilter.MaxLineCount + 1, false)]
    public void IsSuitable_AcceptsOnlySnippetsWithinTheLineLimits(int lineCount, bool expected)
    {
        Assert.Equal(expected, _filter.IsSuitable(LinesOf(lineCount)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\n")]
    public void IsSuitable_RejectsBlankCode(string code)
    {
        Assert.False(_filter.IsSuitable(code));
    }
}
