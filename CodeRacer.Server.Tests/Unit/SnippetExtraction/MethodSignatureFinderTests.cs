using CodeRacer.Server.Services.SnippetExtraction;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

public class MethodSignatureFinderTests
{
    private readonly MethodSignatureFinder _finder = new();

    private (bool Found, int OpeningBraceLine) Find(string code, int startLine = 0)
    {
        var lines = code.Replace("\r\n", "\n").Split('\n');
        var found = _finder.TryFindOpeningBrace(lines, startLine, out var openingBraceLine);
        return (found, openingBraceLine);
    }

    [Fact]
    public void TryFindOpeningBrace_BraceOnTheSignatureLine()
    {
        Assert.Equal((true, 0), Find("int Add(int a, int b) {\n    return a + b;\n}"));
    }

    [Fact]
    public void TryFindOpeningBrace_BraceOnTheNextNonBlankLine()
    {
        Assert.Equal((true, 2), Find("int Add(int a, int b)\n\n{\n    return a + b;\n}"));
    }

    [Fact]
    public void TryFindOpeningBrace_SignatureOverSeveralLines()
    {
        Assert.Equal((true, 3), Find("int Add(\n    int a,\n    int b)\n{\n}"));
    }

    [Theory]
    [InlineData("if (ready)\n{\n}")]
    [InlineData("for (;;)\n{\n}")]
    [InlineData("foreach (var x in xs) {\n}")]
    [InlineData("while(true) {\n}")]
    [InlineData("switch (kind)\n{\n}")]
    [InlineData("catch (Exception e)\n{\n}")]
    public void TryFindOpeningBrace_ControlFlowIsNotAMethod(string code)
    {
        Assert.False(Find(code).Found);
    }

    [Theory]
    [InlineData("var total = 1;\n{\n}")]
    [InlineData("Run();\nvar x = 1;")]
    [InlineData("int Add(int a, int b);")]
    public void TryFindOpeningBrace_NeedsParenthesesFollowedByABrace(string code)
    {
        var (found, openingBraceLine) = Find(code);

        Assert.False(found);
        Assert.Equal(-1, openingBraceLine);
    }

    [Fact]
    public void TryFindOpeningBrace_SignatureThatNeverCloses()
    {
        Assert.False(Find("int Add(\n    int a,").Found);
    }

    [Fact]
    public void TryFindOpeningBrace_StartsAtTheGivenLine()
    {
        const string code = "// helper\nvoid Run() {\n}";

        Assert.False(Find(code, startLine: 0).Found);
        Assert.Equal((true, 1), Find(code, startLine: 1));
    }
}
