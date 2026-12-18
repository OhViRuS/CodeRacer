using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit.SnippetExtraction;

/// <summary>
/// Tests the extractor as a coordinator, with every step replaced by a test double. The real
/// parsers, formatter and filter together are covered by SourceSnippetExtractorTests.
/// </summary>
public class SourceSnippetExtractorUnitTests
{
    private readonly ISnippetFormatter _formatter = Substitute.For<ISnippetFormatter>();
    private readonly ISnippetFilter _filter = Substitute.For<ISnippetFilter>();

    public SourceSnippetExtractorUnitTests()
    {
        _formatter.Format(Arg.Any<string>()).Returns(call => call.Arg<string>().Trim());
        _filter.IsSuitable(Arg.Any<string>()).Returns(true);
    }

    private static ICodeBlockParser Parser(ProgrammingLanguage language, params string[] blocks)
    {
        var parser = Substitute.For<ICodeBlockParser>();
        parser.SupportedLanguages.Returns([language]);
        parser.FindBlocks(Arg.Any<IReadOnlyList<string>>()).Returns(blocks);
        return parser;
    }

    private SourceSnippetExtractor CreateExtractor(params ICodeBlockParser[] parsers) =>
        new(parsers, _formatter, _filter);

    [Fact]
    public void Extract_UsesTheParserForTheFilesLanguage()
    {
        var python = Parser(ProgrammingLanguage.Python, "def a(): pass");
        var cpp = Parser(ProgrammingLanguage.Cpp, "void a() {}");
        var extractor = CreateExtractor(python, cpp);

        var result = extractor.Extract(ProgrammingLanguage.Cpp, "void a() {}");

        Assert.Equal("void a() {}", Assert.Single(result).Code);
        python.DidNotReceive().FindBlocks(Arg.Any<IReadOnlyList<string>>());
    }

    [Fact]
    public void Extract_SplitsTheContentIntoLinesWithNormalizedLineEndings()
    {
        var parser = Parser(ProgrammingLanguage.Python);
        var extractor = CreateExtractor(parser);

        extractor.Extract(ProgrammingLanguage.Python, "a\r\nb\rc\nd");

        parser.Received(1).FindBlocks(Arg.Is<IReadOnlyList<string>>(lines =>
            lines.SequenceEqual(new[] { "a", "b", "c", "d" })));
    }

    [Fact]
    public void Extract_ReturnsNothingForALanguageWithoutAParser()
    {
        var extractor = CreateExtractor(Parser(ProgrammingLanguage.Python, "def a(): pass"));

        Assert.Empty(extractor.Extract(ProgrammingLanguage.JavaScript, "function a() {}"));
    }

    [Fact]
    public void Extract_FormatsEachBlockBeforeFilteringIt()
    {
        _formatter.Format("  raw  ").Returns("formatted");
        _filter.IsSuitable("formatted").Returns(false);
        var extractor = CreateExtractor(Parser(ProgrammingLanguage.Python, "  raw  ", "kept"));

        var result = extractor.Extract(ProgrammingLanguage.Python, "content");

        Assert.Equal("kept", Assert.Single(result).Code);
        _filter.Received(1).IsSuitable("formatted");
    }

    [Fact]
    public void Extract_ReturnsAtMostTheMaximumAndStopsAskingForBlocks()
    {
        var produced = 0;
        IEnumerable<string> EndlessBlocks()
        {
            while (true)
            {
                produced++;
                yield return $"block {produced}";
            }
        }

        var parser = Substitute.For<ICodeBlockParser>();
        parser.SupportedLanguages.Returns([ProgrammingLanguage.CSharp]);
        parser.FindBlocks(Arg.Any<IReadOnlyList<string>>()).Returns(_ => EndlessBlocks());
        var extractor = CreateExtractor(parser);

        var result = extractor.Extract(ProgrammingLanguage.CSharp, "content");

        Assert.Equal(SourceSnippetExtractor.MaxSnippetCount, result.Count);
        Assert.Equal(SourceSnippetExtractor.MaxSnippetCount, produced);
    }

    [Fact]
    public void Constructor_RejectsTwoParsersForTheSameLanguage()
    {
        var error = Assert.Throws<ArgumentException>(() => CreateExtractor(
            Parser(ProgrammingLanguage.Python),
            Parser(ProgrammingLanguage.Python)));

        Assert.Contains("Python", error.Message);
    }

    [Fact]
    public void Constructor_RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new SourceSnippetExtractor(null!, _formatter, _filter));
        Assert.Throws<ArgumentNullException>(() => new SourceSnippetExtractor([], null!, _filter));
        Assert.Throws<ArgumentNullException>(() => new SourceSnippetExtractor([], _formatter, null!));
    }

    [Fact]
    public void Extract_RejectsNullContent()
    {
        var extractor = CreateExtractor();

        Assert.Throws<ArgumentNullException>(() => extractor.Extract(ProgrammingLanguage.Python, null!));
    }
}
