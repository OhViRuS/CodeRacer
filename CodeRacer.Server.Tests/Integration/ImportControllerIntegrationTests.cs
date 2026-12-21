using System.Net;
using System.Net.Http.Json;
using System.Text;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Integration tests for ImportController through the real HTTP multipart upload pipeline.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ImportControllerIntegrationTests(CodeRacerWebApplicationFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetRules_Returns200WithSupportedExtensionsAndMaxFileSize()
    {
        var response = await _client.GetAsync("/api/import/rules");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rules = await response.Content.ReadFromJsonAsync<ImportRules>();
        Assert.NotNull(rules);
        Assert.Equal(SourceFileImporter.MaxFileSizeBytes, rules.MaxFileSizeBytes);
        Assert.Contains(".cs", rules.SupportedExtensions);
        Assert.Contains(".cpp", rules.SupportedExtensions);
        Assert.Contains(".py", rules.SupportedExtensions);
        Assert.Contains(".js", rules.SupportedExtensions);
    }

    [Fact]
    public async Task Import_ValidPythonFile_Returns200WithExtractedSnippets()
    {
        var source = "def add(a, b):\n    return a + b\n\nprint(add(2, 3))\n";
        using var content = CreateMultipartContent("sample.py", source);

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ImportedSourceFileResult>();
        Assert.NotNull(result);
        Assert.Equal("sample.py", result.FileName);
        Assert.Equal(ProgrammingLanguage.Python, result.Language);
        Assert.NotEmpty(result.Snippets);
    }

    [Fact]
    public async Task Import_UnsupportedExtension_Returns415()
    {
        using var content = CreateMultipartContent("notes.txt", "hello world");

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Import_EmptyFile_Returns400()
    {
        using var content = CreateMultipartContent("empty.cs", "   \n  ");

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static MultipartFormDataContent CreateMultipartContent(string fileName, string text)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Theory]
    [InlineData("Calculator.cs", "public class Calculator\n{\n    public int Add(int a, int b)\n    {\n        return a + b;\n    }\n}\n", ProgrammingLanguage.CSharp)]
    [InlineData("math.cpp", "int add(int a, int b)\n{\n    return a + b;\n}\n", ProgrammingLanguage.Cpp)]
    [InlineData("math.js", "function add(a, b) {\n    return a + b;\n}\n", ProgrammingLanguage.JavaScript)]
    public async Task Import_EachSupportedLanguage_IsDetectedFromTheExtension(
            string fileName,
            string source,
            ProgrammingLanguage expected)
    {
        using var content = CreateMultipartContent(fileName, source);

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ImportedSourceFileResult>();
        Assert.Equal(expected, result!.Language);
        Assert.NotEmpty(result.Snippets);
    }

    [Fact]
    public async Task Import_FileLargerThanTheLimit_Returns413()
    {
        using var content = CreateMultipartContent("big.py", new string('a', (int)SourceFileImporter.MaxFileSizeBytes + 1));

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Import_FormWithoutAFile_Returns400()
    {
        using var content = new MultipartFormDataContent { { new StringContent("not a file"), "note" } };

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_BinaryFileWithASourceExtension_Returns400()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([0x4D, 0x5A, 0x00, 0x00, 0x90]), "file", "program.cs");

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_FileNameWithAFolderPath_KeepsOnlyTheFileName()
    {
        using var content = CreateMultipartContent("C:\\Users\\someone\\project\\sample.py", "def double(x):\n    return x * 2\n");

        var response = await _client.PostAsync("/api/import", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ImportedSourceFileResult>();
        Assert.Equal("sample.py", result!.FileName);
    }
}
