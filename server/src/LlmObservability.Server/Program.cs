using LlmObservability.Server;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using LlmObservability.Server.Ingestion;
using LlmObservability.Server.Query;
using LlmObservability.Server.OpenApi;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;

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

// Authentication: "who is calling?" SDKs prove it with x-api-key, the dashboard admin with a session cookie.
// No default scheme: every endpoint names the scheme it accepts through its policy.
builder.Services.AddAdminOptions();
// The session cookie is encrypted with these keys. In the database they survive a restart or a new container (ADR 0011).
// The fixed name keeps old cookies readable when the app runs from another folder.
builder.Services.AddDataProtection()
    .SetApplicationName(ServerConstants.ServiceName)
    .PersistKeysToDbContext<AppDbContext>();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationDefaults.Scheme, configureOptions: null)
    .AddAdminCookie();

// Authorization: "may they call this endpoint?"
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ApiKeyAuthenticationDefaults.Policy, policy => policy
        .AddAuthenticationSchemes(ApiKeyAuthenticationDefaults.Scheme)
        .RequireAuthenticatedUser())
    .AddPolicy(AdminAuthenticationDefaults.Policy, policy => policy
        .AddAuthenticationSchemes(AdminAuthenticationDefaults.Scheme)
        .RequireAuthenticatedUser());
builder.Services.AddLoginRateLimit();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = ServerConstants.ServiceName }))
    .WithTags("Health");
app.MapApiKeyEndpoints();
app.MapAdminAuthEndpoints();
app.MapIngestionEndpoints();
app.MapTraceQueryEndpoints();
app.MapProjectQueryEndpoints();
app.MapMetricsQueryEndpoints();
app.MapApiKeyManagementEndpoints();
app.MapApiDocumentation();

app.WarnIfExampleAdminPassword();

// Runs before the server listens, so no request ever sees an outdated schema.
await app.MigrateDatabaseIfEnabledAsync();
await DefaultProjectBootstrap.RunIfEnabledAsync(app);

await app.RunAsync();
