using System.Net;
using System.Net.Http.Json;
using Dicom.Core;
using Dicom.Core.Tests;
using Dicom.Infrastructure;
using Dicom.Infrastructure.Tests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Dicom.Api.Tests;

/// <summary>Imports the test data once. All tests of this class only read.</summary>
public sealed class ImportedTestData(SqlServerFixture server) : IAsyncLifetime
{
    private ApiFactory _api = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await server.CreateDatabaseAsync());
        Client = _api.CreateClient();

        await using var scope = _api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ImportService>().ImportFolderAsync(TestData.Root);
        // One study with two different series: CT of the chest and MR of the head.
        await scope.ServiceProvider.GetRequiredService<DicomDbContext>().AddMixedStudyAsync();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _api.DisposeAsync();
    }
}

internal static class MixedStudy
{
    public const string Uid = "1.2.3.500";

    public static Task AddMixedStudyAsync(this DicomDbContext database)
    {
        var study = new Study
        {
            StudyInstanceUid = Uid,
            PatientPseudonym = new Pseudonymizer(TestData.Salt).CreatePseudonym("TEST-0500"),
            StudyDate = new DateOnly(2024, 1, 1),
        };
        database.Series.AddRange(
            new Series { SeriesInstanceUid = "1.2.3.501", Modality = "CT", BodyPartExamined = "CHEST", Study = study },
            new Series { SeriesInstanceUid = "1.2.3.502", Modality = "MR", BodyPartExamined = "HEAD", Study = study });
        return database.SaveChangesAsync();
    }
}

[Collection(SqlServerCollection.Name)]
public sealed class StudiesApiTests(ImportedTestData data) : IClassFixture<ImportedTestData>
{
    [Theory]
    [Trait("Requirement", "REQ-005")]
    // Expected study dates, newest first; "-" is the study without a date.
    [InlineData("", "20260514 20260227 20260118 20250912 20250605 20250422 20250310 20240101 -")]
    [InlineData("modality=CT", "20260514 20260118 20250422 20250310 20240101")]
    [InlineData("bodyPart=HEAD", "20260514 20260227 20250912 20240101")]
    [InlineData("dateFrom=2025-06-05", "20260514 20260227 20260118 20250912 20250605")]
    [InlineData("dateTo=2025-04-22", "20250422 20250310 20240101")]
    [InlineData("dateFrom=2025-04-22&dateTo=2025-09-12", "20250912 20250605 20250422")]
    [InlineData("modality=MR&bodyPart=HEAD&dateFrom=2026-01-01", "20260227")]
    [InlineData("modality=US", "")]
    public async Task Filters_ReturnExactlyTheMatchingStudies(string query, string expectedDates)
    {
        var result = await SearchAsync(query);

        Assert.Equal(expectedDates, string.Join(' ', result.Items.Select(s => s.StudyDate?.ToString("yyyyMMdd") ?? "-")));
        Assert.Equal(result.Items.Count, result.TotalCount);
    }

    [Theory]
    [Trait("Requirement", "REQ-005")]
    [InlineData("CT", "CHEST", true)]
    [InlineData("MR", "HEAD", true)]
    [InlineData("CT", "HEAD", false)] // Both values occur in the study, but in different series.
    [InlineData("MR", "CHEST", false)]
    public async Task ModalityAndBodyPart_MustMatchTheSameSeries(string modality, string bodyPart, bool isFound)
    {
        var result = await SearchAsync($"modality={modality}&bodyPart={bodyPart}");

        Assert.Equal(isFound, result.Items.Any(study => study.StudyInstanceUid == MixedStudy.Uid));
    }

    [Fact]
    [Trait("Requirement", "REQ-012")]
    public async Task Pages_ContainEveryStudyExactlyOnceInAFixedOrder()
    {
        var all = await SearchAsync("");
        var paged = new List<StudySummary>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await SearchAsync($"page={page}&pageSize=4");
            Assert.Equal((page, 4, 9), (result.Page, result.PageSize, result.TotalCount));
            paged.AddRange(result.Items);
        }

        Assert.Equal(all.Items.Select(study => study.Id), paged.Select(study => study.Id));
        Assert.Empty((await SearchAsync("page=4&pageSize=4")).Items);
    }

    [Fact]
    [Trait("Requirement", "REQ-012")]
    public async Task StudySeriesAndInstances_CanBeRetrieved()
    {
        var summary = Assert.Single((await SearchAsync("bodyPart=ABDOMEN")).Items);
        Assert.Equal((2, 6), (summary.SeriesCount, summary.InstanceCount));
        Assert.Equal(["CT"], summary.Modalities);
        Assert.Equal(["ABDOMEN"], summary.BodyParts);

        var study = (await data.Client.GetFromJsonAsync<StudyDetail>($"/api/studies/{summary.Id}"))!;
        Assert.Equal(summary.StudyInstanceUid, study.StudyInstanceUid);
        Assert.Equal([3, 3], study.Series.Select(series => series.InstanceCount));

        var instances = (await data.Client.GetFromJsonAsync<InstanceSummary[]>(
            $"/api/series/{study.Series[0].Id}/instances"))!;
        Assert.Equal(3, instances.Length);
        Assert.All(instances, i => Assert.Equal((512, 512, 1.5m), (i.Rows, i.Columns, i.SliceThickness)));
    }

    [Theory]
    [Trait("Requirement", "REQ-012")]
    [InlineData("/api/studies/999999")]
    [InlineData("/api/series/999999/instances")]
    public async Task UnknownId_GivesNotFound(string url)
    {
        var response = await data.Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [Trait("Requirement", "REQ-013")]
    [Trait("Requirement", "REQ-014")]
    [InlineData("studies?dateFrom=Muster", "dateFrom")]
    [InlineData("studies?dateTo=2025-13-99", "dateTo")]
    [InlineData("studies?dateFrom=03/04/2025", "dateFrom")]
    [InlineData("studies?dateFrom=2025-02-01&dateTo=2025-01-01", "dateFrom")]
    [InlineData("studies?page=0", "page")]
    [InlineData("studies?page=Muster", "page")]
    [InlineData("studies?pageSize=101", "pageSize")]
    [InlineData("studies?modality=Muster-Max-Muster-Max", "modality")]
    [InlineData("studies/Muster", "id")]
    [InlineData("series/Muster/instances", "id")]
    public async Task InvalidInput_NamesTheFieldButNotTheValue(string url, string field)
    {
        var response = await data.Client.GetAsync("/api/" + url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([field], problem!.Errors.Keys);
        Assert.DoesNotContain("Muster", await response.Content.ReadAsStringAsync());
    }

    private async Task<PagedResult<StudySummary>> SearchAsync(string query) =>
        (await data.Client.GetFromJsonAsync<PagedResult<StudySummary>>("/api/studies?" + query))!;
}
