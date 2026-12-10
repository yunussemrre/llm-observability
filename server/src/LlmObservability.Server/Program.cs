using LlmObservability.Server;
using LlmObservability.Server.ApiKeys;
using LlmObservability.Server.Data;

var builder = WebApplication.CreateBuilder(args);

// Connection string comes from user-secrets (dev) or the ConnectionStrings__Postgres env var (Docker).
// It is never stored in appsettings or code.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseAppDatabase(builder.Configuration.GetConnectionString(ServerConstants.ConnectionStringName)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ApiKeyService>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = ServerConstants.ServiceName }));

// Runs before the server listens, so no request ever sees an outdated schema.
await app.MigrateDatabaseIfEnabledAsync();

await app.RunAsync();
