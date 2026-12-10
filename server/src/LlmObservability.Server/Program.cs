using LlmObservability.Server;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Auth;
using LlmObservability.Server.Data;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Connection string comes from user-secrets (dev) or the ConnectionStrings__Postgres env var (Docker).
// It is never stored in appsettings or code.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseAppDatabase(builder.Configuration.GetConnectionString(ServerConstants.ConnectionStringName)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ApiKeyService>();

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

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = ServerConstants.ServiceName }));
app.MapApiKeyEndpoints();

// Runs before the server listens, so no request ever sees an outdated schema.
await app.MigrateDatabaseIfEnabledAsync();

await app.RunAsync();
