using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Dicom.Infrastructure.Tests;

/// <summary>Proves that tests can start a real, disposable SQL Server. Requires Docker.</summary>
public class SqlServerSmokeTests : IAsyncLifetime
{
    // Keep this tag in sync with docker-compose.yml.
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    [Fact]
    public async Task Container_AnswersQuery()
    {
        await using var connection = new SqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT 1", connection);

        var result = await command.ExecuteScalarAsync();

        Assert.Equal(1, result);
    }
}
