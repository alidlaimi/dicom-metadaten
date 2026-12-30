using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dicom.Api.Tests;

/// <summary>Starts the API in memory and calls it over HTTP.</summary>
public class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
