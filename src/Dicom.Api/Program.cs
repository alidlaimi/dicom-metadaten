using System.Text.Json;
using System.Text.Json.Serialization;
using Dicom.Api;
using Dicom.Core;
using Dicom.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Register services in the dependency injection container.
// Singleton: one object for the whole application. Scoped: one object per request.
builder.Services.AddSingleton(services =>
    new Pseudonymizer(services.GetRequiredService<IConfiguration>()["PSEUDONYM_SALT"]));
builder.Services.AddSingleton<DicomMetadataReader>();
builder.Services.AddDbContext<DicomDbContext>((services, options) =>
    options.UseSqlServer(CreateConnectionString(services.GetRequiredService<IConfiguration>())));
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<StudyQueries>();

builder.Services
    .AddControllers(options =>
    {
        // The default messages repeat the input, which could be a patient name (REQ-014).
        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((_, field) => $"The value is not valid for {field}.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "The value is not valid.");
        messages.SetValueIsInvalidAccessor(_ => "The value is not valid.");
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
// The OpenAPI document reads these options instead of the controller options.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    // Numbers are always numbers. The default would describe them as "number or text".
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddHealthChecks().AddDbContextCheck<DicomDbContext>();
builder.Services.AddOpenApi(options => options.AddSchemaTransformer((schema, context, _) =>
{
    // The API always sends all fields of its own types, so none of them is optional for the client.
    if (context.JsonTypeInfo.Type.Namespace?.StartsWith("Dicom") == true && schema.Properties is not null)
    {
        schema.Required = schema.Properties.Keys.ToHashSet();
    }

    return Task.CompletedTask;
}));

var app = builder.Build();

// Create the pseudonymizer now, so that the API does not start without a salt (REQ-007).
app.Services.GetRequiredService<Pseudonymizer>();

// Bring the database to the current schema before the first request.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DicomDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "DICOM-Metadaten API"));
}

app.MapControllers();
app.MapGet("/health", async (HealthCheckService healthChecks, CancellationToken cancellationToken) =>
    {
        var report = await healthChecks.CheckHealthAsync(cancellationToken);
        return report.Status == HealthStatus.Healthy
            ? Results.Ok(new HealthResponse("healthy"))
            : Results.Json(new HealthResponse("unhealthy"), statusCode: StatusCodes.Status503ServiceUnavailable);
    })
    .WithTags("Health")
    .WithSummary("Checks the API and its database")
    .Produces<HealthResponse>()
    .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable);

app.Run();

// The password comes from a separate setting, so that appsettings.json contains no secret.
static string CreateConnectionString(IConfiguration configuration)
{
    var connectionString = new SqlConnectionStringBuilder(configuration.GetConnectionString("Dicom"));
    if (configuration["DB_SA_PASSWORD"] is { Length: > 0 } password)
    {
        connectionString.Password = password;
    }

    return connectionString.ConnectionString;
}

internal sealed record HealthResponse(string Status);
