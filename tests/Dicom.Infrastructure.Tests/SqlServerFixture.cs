using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Testcontainers.MsSql;

namespace Dicom.Infrastructure.Tests;

/// <summary>Starts one real SQL Server for all tests. Each test gets its own empty database.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    // Keep this tag in sync with docker-compose.yml.
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04").Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task<TestDatabase> CreateDatabaseAsync()
    {
        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "test_" + Guid.NewGuid().ToString("N"),
        };
        var database = new TestDatabase(connectionString.ConnectionString);
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();
        return database;
    }
}

public sealed class TestDatabase(string connectionString)
{
    public string ConnectionString => connectionString;

    public DicomDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<DicomDbContext>()
            .UseSqlServer(connectionString)
            .AddInterceptors(interceptors)
            .Options);
}

[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
