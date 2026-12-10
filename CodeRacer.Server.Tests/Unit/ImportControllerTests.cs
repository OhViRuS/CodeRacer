using System.Text;
using CodeRacer.Server.Controllers;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class ImportControllerTests
{
    private readonly ISourceFileImporter _importer = Substitute.For<ISourceFileImporter>();
    private readonly ISourceSnippetExtractor _extractor = Substitute.For<ISourceSnippetExtractor>();
    private readonly ImportController _controller;

    public ImportControllerTests()
    {
        _controller = new ImportController(_importer, _extractor);
    }

    [Fact]
    public void Constructor_NullDependencies_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new ImportController(null!, _extractor));
        Assert.Throws<ArgumentNullException>(() => new ImportController(_importer, null!));
    }

    [Fact]
    public void GetRules_ReturnsOkWithImporterRules()
    {
        var rules = new ImportRules([".cs", ".py"], 1024);
        _importer.Rules.Returns(rules);

        var response = _controller.GetRules();

        var ok = Assert.IsType<OkObjectResult>(response.Result);
        Assert.Same(rules, ok.Value);
    }

    [Fact]
    public async Task Import_NullFile_ReturnsBadRequestWithoutCallingImporter()
    {
        var response = await _controller.Import(null, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(response.Result);
        await _importer.DidNotReceive()
            .ImportAsync(Arg.Any<string?>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Import_ValidFile_ReturnsOkWithExtractedSnippetsAndForwardsToken()
    {
        using var cts = new CancellationTokenSource();
        var file = CreateFormFile("demo.py", "def greet():\n    print('hi')");
        var imported = new ImportedSourceFile(
            "demo.py",
            ProgrammingLanguage.Python,
            "def greet():\n    print('hi')");
        IReadOnlyList<ExtractedSourceSnippet> snippets =
        [
            new() { Code = imported.Content }
        ];

        _importer.ImportAsync("demo.py", Arg.Any<Stream>(), cts.Token).Returns(imported);
        _extractor.Extract(ProgrammingLanguage.Python, imported.Content).Returns(snippets);

        var response = await _controller.Import(file, cts.Token);

        var ok = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<ImportedSourceFileResult>(ok.Value);
        Assert.Equal("demo.py", payload.FileName);
        Assert.Equal(ProgrammingLanguage.Python, payload.Language);
        Assert.Equal(imported.Content, payload.Content);
        Assert.Same(snippets, payload.Snippets);
        await _importer.Received(1).ImportAsync("demo.py", Arg.Any<Stream>(), cts.Token);
    }

    [Theory]
    [InlineData(ImportFailureReason.FileTooLarge, StatusCodes.Status413PayloadTooLarge)]
    [InlineData(ImportFailureReason.UnsupportedExtension, StatusCodes.Status415UnsupportedMediaType)]
    [InlineData(ImportFailureReason.EmptyFile, StatusCodes.Status400BadRequest)]
    [InlineData(ImportFailureReason.NotTextFile, StatusCodes.Status400BadRequest)]
    [InlineData(ImportFailureReason.NoFile, StatusCodes.Status400BadRequest)]
    public async Task Import_ImporterThrowsImportedFileException_MapsReasonToStatusCode(
        ImportFailureReason reason,
        int expectedStatusCode)
    {
        var file = CreateFormFile("bad.txt", "data");
        _importer.ImportAsync("bad.txt", Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns<Task<ImportedSourceFile>>(_ => throw new ImportedFileException(reason, "Import failed."));

        var response = await _controller.Import(file, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(response.Result);
        Assert.Equal(expectedStatusCode, objectResult.StatusCode);
    }

    private static IFormFile CreateFormFile(string fileName, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "file", fileName);
    }
}
