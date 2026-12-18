using CodeRacer.Server.Models;
using CodeRacer.Server.Services.SnippetExtraction;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

public class PythonBlockParserTests
{
    private readonly PythonBlockParser _parser = new();

    private static string[] Lines(string code) => code.Replace("\r\n", "\n").Split('\n');

    [Fact]
    public void SupportedLanguages_IsPythonOnly()
    {
        Assert.Equal([ProgrammingLanguage.Python], _parser.SupportedLanguages);
    }

    [Fact]
    public void FindBlocks_EndsAFunctionWhenTheIndentationGoesBack()
    {
        var lines = Lines("""
            def add(a, b):
                total = a + b
                return total

            print(add(1, 2))
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.Equal("def add(a, b):\n    total = a + b\n    return total\n", block);
    }

    [Fact]
    public void FindBlocks_FindsAsyncFunctionsAndMethodsInAClass()
    {
        var lines = Lines("""
            class Client:
                async def fetch(self):
                    return await self.get()

                def close(self):
                    self.closed = True
            """);

        var blocks = _parser.FindBlocks(lines).ToList();

        Assert.Equal(2, blocks.Count);
        Assert.StartsWith("    async def fetch(self):", blocks[0]);
        Assert.StartsWith("    def close(self):", blocks[1]);
    }

    [Fact]
    public void FindBlocks_SkipsFunctionsNestedInsideAReturnedFunction()
    {
        var lines = Lines("""
            def outer():
                def inner():
                    return 1
                return inner()
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.StartsWith("def outer():", block);
        Assert.EndsWith("return inner()", block);
    }

    [Fact]
    public void FindBlocks_RunsAFunctionAtTheEndOfTheFileToTheLastLine()
    {
        var lines = Lines("def last():\n    return 1");

        Assert.Equal("def last():\n    return 1", Assert.Single(_parser.FindBlocks(lines)));
    }

    [Fact]
    public void FindBlocks_IgnoresLinesThatOnlyMentionDef()
    {
        var lines = Lines("""
            undefined = 1
            definition = "def x():"
            """);

        Assert.Empty(_parser.FindBlocks(lines));
    }

    [Fact]
    public void FindBlocks_RejectsNullRightAway()
    {
        // Thrown by the call itself, before the result is read, like BraceBlockParser.
        Assert.Throws<ArgumentNullException>(() => _parser.FindBlocks(null!));
    }
}
