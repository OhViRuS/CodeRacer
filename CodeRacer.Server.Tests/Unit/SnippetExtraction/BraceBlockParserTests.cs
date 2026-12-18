using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services.SnippetExtraction;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

/// <summary>
/// Brace-based parsing with the real start and end finders. The finders are also tested on
/// their own (MethodSignatureFinderTests, StructuralBraceMatcherTests).
/// </summary>
public class BraceBlockParserTests
{
    private readonly BraceBlockParser _parser = new(new MethodSignatureFinder(), new StructuralBraceMatcher());

    private static string[] Lines(string code) => code.Replace("\r\n", "\n").Split('\n');

    [Fact]
    public void SupportedLanguages_AreTheBraceBasedOnes()
    {
        Assert.Equal(
            [ProgrammingLanguage.CSharp, ProgrammingLanguage.Cpp, ProgrammingLanguage.JavaScript],
            _parser.SupportedLanguages);
    }

    [Fact]
    public void FindBlocks_ReturnsEachMethodWithItsOriginalIndentation()
    {
        var lines = Lines("""
            class A
            {
                int One()
                {
                    return 1;
                }

                int Two() {
                    return 2;
                }
            }
            """);

        var blocks = _parser.FindBlocks(lines).ToList();

        Assert.Equal(2, blocks.Count);
        Assert.Equal("    int One()\n    {\n        return 1;\n    }", blocks[0]);
        Assert.Equal("    int Two() {\n        return 2;\n    }", blocks[1]);
    }

    [Fact]
    public void FindBlocks_SkipsFunctionsNestedInsideAReturnedBlock()
    {
        var lines = Lines("""
            function outer() {
                function inner() {
                    return 1;
                }
                return inner();
            }
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.StartsWith("function outer()", block);
    }

    [Theory]
    [InlineData("if (x > 0)")]
    [InlineData("for (int i = 0; i < 3; i++)")]
    [InlineData("foreach(var item in items)")]
    [InlineData("while (running)")]
    [InlineData("switch (value)")]
    [InlineData("catch (Exception e)")]
    public void FindBlocks_IgnoresControlFlowBlocks(string header)
    {
        var lines = Lines($$"""
            {{header}}
            {
                Work();
            }
            """);

        Assert.Empty(_parser.FindBlocks(lines));
    }

    [Theory]
    [InlineData("string s = \"}\";")]
    [InlineData("char c = '}';")]
    [InlineData("// } in a comment")]
    [InlineData("/* } in a block comment */")]
    [InlineData("var t = `} in a template`;")]
    [InlineData("var v = @\"} in a \"\"verbatim\"\" string\";")]
    [InlineData("var r = \"\"\"} in a raw string\"\"\";")]
    public void FindBlocks_IgnoresClosingBracesInsideLiteralsAndComments(string bodyLine)
    {
        var lines = Lines($$"""
            void Run()
            {
                {{bodyLine}}
                Done();
            }
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.EndsWith("Done();\n}", block);
    }

    [Fact]
    public void FindBlocks_KeepsABlockCommentThatSpansLines()
    {
        var lines = Lines("""
            void Run()
            {
                /* starts here }
                   still a comment } */
                Done();
            }
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.EndsWith("Done();\n}", block);
    }

    [Fact]
    public void FindBlocks_FindsASignatureSplitOverSeveralLines()
    {
        var lines = Lines("""
            int Add(
                int a,
                int b)
            {
                return a + b;
            }
            """);

        var block = Assert.Single(_parser.FindBlocks(lines));

        Assert.StartsWith("int Add(", block);
    }

    [Fact]
    public void FindBlocks_SkipsAMethodThatIsNeverClosed()
    {
        var lines = Lines("""
            void Broken()
            {
                Work();
            """);

        Assert.Empty(_parser.FindBlocks(lines));
    }

    [Fact]
    public void FindBlocks_SkipsACallThatIsNotFollowedByABlock()
    {
        var lines = Lines("""
            Console.WriteLine("hi");
            var x = 1;
            """);

        Assert.Empty(_parser.FindBlocks(lines));
    }

    [Fact]
    public void FindBlocks_ProducesBlocksLazily()
    {
        var startFinder = Substitute.For<IBlockStartFinder>();
        startFinder
            .TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), Arg.Any<int>(), out Arg.Any<int>())
            .Returns(call =>
            {
                call[2] = call.ArgAt<int>(1);
                return true;
            });
        var endFinder = Substitute.For<IBlockEndFinder>();
        endFinder
            .TryFindClosingBrace(Arg.Any<IReadOnlyList<string>>(), Arg.Any<int>(), out Arg.Any<int>())
            .Returns(call =>
            {
                call[2] = call.ArgAt<int>(1);
                return true;
            });
        var parser = new BraceBlockParser(startFinder, endFinder);

        // Taking the first block must not look at the rest of the file.
        var first = parser.FindBlocks(["block A", "block B", "block C"]).First();

        Assert.Equal("block A", first);
        startFinder.Received(1).TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 0, out Arg.Any<int>());
        startFinder.DidNotReceive().TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 1, out Arg.Any<int>());
        startFinder.DidNotReceive().TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 2, out Arg.Any<int>());
    }

    [Fact]
    public void FindBlocks_ReturnsWhatTheInjectedFindersMark()
    {
        var startFinder = Substitute.For<IBlockStartFinder>();
        var endFinder = Substitute.For<IBlockEndFinder>();
        startFinder
            .TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 1, out Arg.Any<int>())
            .Returns(call =>
            {
                call[2] = 2;
                return true;
            });
        endFinder
            .TryFindClosingBrace(Arg.Any<IReadOnlyList<string>>(), 2, out Arg.Any<int>())
            .Returns(call =>
            {
                call[2] = 3;
                return true;
            });
        var parser = new BraceBlockParser(startFinder, endFinder);

        var block = Assert.Single(parser.FindBlocks(["zero", "one", "two", "three", "four"]));

        Assert.Equal("one\ntwo\nthree", block);
        // After a block the parser continues below it: lines 2 and 3 are never checked as starts.
        startFinder.DidNotReceive().TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 2, out Arg.Any<int>());
        startFinder.DidNotReceive().TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 3, out Arg.Any<int>());
        startFinder.Received(1).TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), 4, out Arg.Any<int>());
    }

    [Fact]
    public void FindBlocks_SkipsAStartWhoseEndIsNotFound()
    {
        var startFinder = Substitute.For<IBlockStartFinder>();
        var endFinder = Substitute.For<IBlockEndFinder>();
        startFinder
            .TryFindOpeningBrace(Arg.Any<IReadOnlyList<string>>(), Arg.Any<int>(), out Arg.Any<int>())
            .Returns(true);
        endFinder
            .TryFindClosingBrace(Arg.Any<IReadOnlyList<string>>(), Arg.Any<int>(), out Arg.Any<int>())
            .Returns(false);
        var parser = new BraceBlockParser(startFinder, endFinder);

        Assert.Empty(parser.FindBlocks(["a", "b"]));
    }

    [Fact]
    public void Constructor_And_FindBlocks_RejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new BraceBlockParser(null!, new StructuralBraceMatcher()));
        Assert.Throws<ArgumentNullException>(() => new BraceBlockParser(new MethodSignatureFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => _parser.FindBlocks(null!));
    }
}
