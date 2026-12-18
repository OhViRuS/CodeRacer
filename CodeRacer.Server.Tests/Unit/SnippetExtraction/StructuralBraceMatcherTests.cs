using CodeRacer.Server.Services.SnippetExtraction;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

public class StructuralBraceMatcherTests
{
    private readonly StructuralBraceMatcher _matcher = new();

    private (bool Found, int EndLine) Match(string code, int openingBraceLine = 0)
    {
        var lines = code.Replace("\r\n", "\n").Split('\n');
        var found = _matcher.TryFindClosingBrace(lines, openingBraceLine, out var endLine);
        return (found, endLine);
    }

    [Fact]
    public void TryFindClosingBrace_FindsTheMatchingBraceAcrossNestedBlocks()
    {
        Assert.Equal((true, 4), Match("void Run() {\n    if (x) {\n        y();\n    }\n}\nvoid Next() {}"));
    }

    [Fact]
    public void TryFindClosingBrace_OneLineBlock()
    {
        Assert.Equal((true, 0), Match("void Run() { y(); }"));
    }

    [Fact]
    public void TryFindClosingBrace_StartsCountingAtTheOpeningBraceLine()
    {
        Assert.Equal((true, 3), Match("void Run()\n{\n    y();\n}", openingBraceLine: 1));
    }

    [Theory]
    [InlineData("string s = \"{ not a block\";")]
    [InlineData("string s = \"escaped \\\" { quote\";")]
    [InlineData("char c = '{';")]
    [InlineData("var s = '\\'}' + \"\\\"}\";")]
    [InlineData("// {")]
    [InlineData("/* { */")]
    [InlineData("var t = `{ ${x}`;")]
    [InlineData("var v = @\"{ \"\" {\";")]
    [InlineData("var r = \"\"\"{ \"\" {\"\"\";")]
    public void TryFindClosingBrace_IgnoresBracesInLiteralsAndComments(string bodyLine)
    {
        Assert.Equal((true, 3), Match($"void Run() {{\n    {bodyLine}\n    done();\n}}"));
    }

    [Fact]
    public void TryFindClosingBrace_KeepsCommentsAndRawStringsOpenOverSeveralLines()
    {
        const string code = """""
            void Run() {
                /* a comment with }
                   over two lines } */
                var raw = """"
                    } inside a raw string
                    """";
            }
            """"";

        Assert.Equal((true, 6), Match(code));
    }

    [Fact]
    public void TryFindClosingBrace_DoesNotLetAnUnclosedStringSpillIntoTheNextLine()
    {
        // An ordinary string cannot span lines, so the brace on the next line still counts.
        Assert.Equal((true, 2), Match("void Run() {\n    var s = \"unterminated;\n}"));
    }

    [Fact]
    public void TryFindClosingBrace_UnclosedBlock()
    {
        var (found, endLine) = Match("void Run() {\n    y();");

        Assert.False(found);
        Assert.Equal(-1, endLine);
    }

    [Fact]
    public void TryFindClosingBrace_LineWithoutAnyBrace()
    {
        Assert.False(Match("void Run()\n    y();").Found);
    }

    [Fact]
    public void TryFindClosingBrace_KeepsNoStateBetweenCalls()
    {
        // A block comment left open in one call must not affect the next one.
        Assert.False(Match("void A() {\n    /* never closed").Found);
        Assert.Equal((true, 0), Match("void B() { }"));
    }
}
