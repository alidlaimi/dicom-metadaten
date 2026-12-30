using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dicom.Core.Tests;
using Dicom.Infrastructure;
using Dicom.Infrastructure.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dicom.Api.Tests;

/// <summary>Start, health, errors and documentation.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class ApiBehaviourTests(SqlServerFixture server)
{
    [Theory]
    [Trait("Requirement", "REQ-007")]
    [InlineData("")]
    [InlineData("too-short")]
    public async Task WithoutValidSalt_TheApiDoesNotStart(string salt)
    {
        await using var api = new ApiFactory(await server.CreateDatabaseAsync(), salt: salt);

        var exception = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("The pseudonym salt is missing or shorter", exception.ToString());
    }

    [Fact]
    public async Task Health_AlsoChecksTheDatabase()
    {
        var database = await server.CreateDatabaseAsync();
        await using var api = new ApiFactory(database);
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);

        await using (var context = database.CreateContext())
        {
            await context.Database.EnsureDeletedAsync();
        }

        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("""{"status":"unhealthy"}""", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [Trait("Requirement", "REQ-014")]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task UnexpectedError_ShowsNoDetailsInResponseAndLog(string environment)
    {
        await using var api = new ApiFactory(
            await server.CreateDatabaseAsync(),
            environment,
            configureServices: services => services.AddScoped<StudyQueries>(
                _ => throw new InvalidOperationException("Muster^Max")));
        using var client = api.CreateClient();

        var response = await client.GetAsync("/api/studies");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("An unexpected error occurred.", body);
        Assert.DoesNotContain("Muster", body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.Contains(api.Logs, message => message.Contains("InvalidOperationException"));
        Assert.All(api.Logs, message => Assert.DoesNotContain("Muster", message));
    }

    [Fact]
    public async Task Swagger_ShowsAllEndpointsInDevelopment()
    {
        await using var api = new ApiFactory(await server.CreateDatabaseAsync());
        using var client = api.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var operations = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => $"{method.Name} {path.Name}"));

        Assert.Equal(
            ["get /api/series/{id}/instances", "get /api/studies", "get /api/studies/{id}", "get /health", "post /api/imports"],
            operations.Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }

    /// <summary>
    /// The TypeScript types of the web interface are generated from web/openapi.json.
    /// If this test fails, the API has changed: run scripts/update-api-types.ps1.
    /// </summary>
    [Fact]
    public async Task OpenApiFileOfTheWebInterface_MatchesTheApi()
    {
        await using var api = new ApiFactory(await server.CreateDatabaseAsync());
        using var client = api.CreateClient();
        var document = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!.AsObject();
        document.Remove("servers"); // Contains the address of the test server.
        var current = document.ToJsonString(new JsonSerializerOptions { WriteIndented = true, NewLine = "\n" }) + "\n";
        var file = Path.Combine(TestData.Root, "..", "web", "openapi.json");

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(file, current);
        }

        Assert.Equal(await File.ReadAllTextAsync(file), current);
    }

    [Fact]
    public async Task Swagger_IsNotAvailableInProduction()
    {
        await using var api = new ApiFactory(await server.CreateDatabaseAsync(), "Production");
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }
}
