using System.Net;
using System.Net.Http.Json;
using Dicom.Api.Controllers;
using Dicom.Core;
using Dicom.Core.Tests;
using Dicom.Infrastructure.Tests;
using Microsoft.AspNetCore.Mvc;

namespace Dicom.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class ImportsApiTests(SqlServerFixture server) : IAsyncLifetime
{
    private const string ValidFile = "01-valid/study-01/series-1/instance-01.dcm";
    private ApiFactory _api = null!;

    public async Task InitializeAsync() => _api = new ApiFactory(await server.CreateDatabaseAsync());

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    [Trait("Requirement", "REQ-003")]
    [Trait("Requirement", "REQ-010")]
    public async Task UploadedTestData_GivesTheSameNumbersAsTheFolderImport()
    {
        var files = TestData.ReadManifest().Select(entry => (entry.Path, Read(entry.Path))).ToArray();

        var first = await UploadAsync(files);
        var second = await UploadAsync(files);

        Assert.Equal((36, 1, 8), (first.Imported, first.Skipped, first.Rejected));
        Assert.Equal((0, 37, 8), (second.Imported, second.Skipped, second.Rejected));
        // The order of the request is kept.
        Assert.Equal(
            TestData.ReadManifest().Select(entry => (entry.Path.Split('/')[^1], entry.Reason)),
            first.Files.Select(file => (file.FileName, file.Reason)));
    }

    [Theory]
    [Trait("Requirement", "REQ-013")]
    [Trait("Requirement", "REQ-014")]
    [InlineData("../../Muster^Max.dcm")]
    [InlineData(@"C:\Windows\Muster^Max.dcm")]
    public async Task FileName_IsOnlyALabelAndNeverLogged(string fileName)
    {
        var report = await UploadAsync((fileName, Read(ValidFile)), (fileName, "no DICOM"u8.ToArray()));

        Assert.Equal((1, 0, 1), (report.Imported, report.Skipped, report.Rejected));
        Assert.All(report.Files, file => Assert.Equal("Muster^Max.dcm", file.FileName));
        Assert.Contains(_api.Logs, message => message.StartsWith("File 2 rejected"));
        Assert.All(_api.Logs, message => Assert.DoesNotContain("Muster", message));
    }

    [Fact]
    [Trait("Requirement", "REQ-013")]
    public async Task ServerPathInsteadOfFile_IsRefused()
    {
        using var form = new MultipartFormDataContent { { new StringContent(TestData.Root), "files" } };

        await AssertFilesErrorAsync(form);
    }

    [Fact]
    [Trait("Requirement", "REQ-013")]
    public async Task TooManyFiles_AreRefused()
    {
        var file = Read(ValidFile);
        var files = Enumerable.Repeat(("a.dcm", file), ImportsController.MaximumFileCount + 1).ToArray();

        await AssertFilesErrorAsync(ApiFactory.CreateUpload(files));
    }

    [Fact]
    [Trait("Requirement", "REQ-013")]
    [Trait("Requirement", "REQ-014")]
    public async Task TooLargeFile_IsRefusedWithoutItsName()
    {
        var body = await AssertFilesErrorAsync(ApiFactory.CreateUpload(
            ("a.dcm", Read(ValidFile)), ("Muster^Max.dcm", new byte[ImportsController.MaximumFileSize + 1])));

        Assert.Contains("File 2 is larger than 20 MB", body);
        Assert.DoesNotContain("Muster", body);
    }

    /// <summary>
    /// The limit for the whole request is enforced by the web server itself, so this test needs the real one (Kestrel).
    /// Every single file is allowed here. Only the sum is too large.
    /// </summary>
    [Fact]
    [Trait("Requirement", "REQ-013")]
    [Trait("Requirement", "REQ-014")]
    public async Task TooLargeRequest_IsRefusedWithTheLimit()
    {
        _api.UseKestrel(0); // 0: any free port
        using var client = _api.CreateClient();
        // The client asks before it sends the content. Otherwise the server may close the connection too early.
        client.DefaultRequestHeaders.ExpectContinue = true;
        var file = new byte[ImportsController.MaximumFileSize - 1];
        using var content = ApiFactory.CreateUpload([.. Enumerable.Repeat(("Muster^Max.dcm", file), 6)]);
        Assert.True(content.Headers.ContentLength > ImportsController.MaximumRequestSize);

        var response = await client.PostAsync("/api/imports", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains($"The max request body size is {ImportsController.MaximumRequestSize} bytes", body);
        Assert.DoesNotContain("Muster", body);
        Assert.All(_api.Logs, message => Assert.DoesNotContain("Muster", message));
    }

    private static byte[] Read(string path) => File.ReadAllBytes(Path.Combine(TestData.Root, path));

    private async Task<ImportReport> UploadAsync(params (string, byte[])[] files)
    {
        using var client = _api.CreateClient();
        var response = await client.PostAsync("/api/imports", ApiFactory.CreateUpload(files));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportReport>(ApiFactory.Json))!;
    }

    private async Task<string> AssertFilesErrorAsync(HttpContent content)
    {
        using var client = _api.CreateClient();
        var response = await client.PostAsync("/api/imports", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["files"], problem!.Errors.Keys);
        return await response.Content.ReadAsStringAsync();
    }
}
