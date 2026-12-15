using LlmObservability.Server;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using LlmObservability.Server.Ingestion;
using LlmObservability.Server.OpenApi;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Connection string comes from user-secrets (dev) or the ConnectionStrings__Postgres env var (Docker).
// It is never stored in appsettings or code.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseAppDatabase(builder.Configuration.GetConnectionString(ServerConstants.ConnectionStringName)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ApiKeyService>();
// Factory: the capacity is read from the app's final configuration when the queue is first needed.
builder.Services.AddSingleton(sp => new IngestionQueue(
    sp.GetRequiredService<IConfiguration>().GetValue(ServerConstants.IngestionQueueCapacityKey, IngestionLimits.DefaultQueueCapacity)));
builder.Services.AddScoped<IngestionWriter>();
builder.Services.AddHostedService<IngestionWorker>();
builder.Services.AddApiDocumentation();

// Authentication: "who is calling?" SDKs prove it with x-api-key. The dashboard cookie scheme comes in #9.
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationDefaults.Scheme, configureOptions: null);

// Authorization: "may they call this endpoint?" SDK endpoints require a valid API key.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ApiKeyAuthenticationDefaults.Policy, policy => policy
        .AddAuthenticationSchemes(ApiKeyAuthenticationDefaults.Scheme)
        .RequireAuthenticatedUser());

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = ServerConstants.ServiceName }))
    .WithTags("Health");
app.MapApiKeyEndpoints();
app.MapIngestionEndpoints();
app.MapApiDocumentation();

// Runs before the server listens, so no request ever sees an outdated schema.
await app.MigrateDatabaseIfEnabledAsync();

await app.RunAsync();
