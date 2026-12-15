using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace LlmObservability.Server.Auth;

/// <summary>Registration of the dashboard admin login (ADR 0005): options, cookie scheme and login rate limit.</summary>
internal static class AdminAuthenticationExtensions
{
    public static IServiceCollection AddAdminOptions(this IServiceCollection services)
    {
        // BindConfiguration reads the app's final configuration, so test overrides apply.
        services.AddOptions<AdminOptions>()
            .BindConfiguration(AdminOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.Username), "Admin:Username is required (env var Admin__Username).")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Password), "Admin:Password is required (env var Admin__Password).")
            .ValidateOnStart(); // fail fast: a server without an admin would have a dashboard nobody can open
        return services;
    }

    public static AuthenticationBuilder AddAdminCookie(this AuthenticationBuilder builder) =>
        builder.AddCookie(AdminAuthenticationDefaults.Scheme, options =>
        {
            options.Cookie.Name = ServerConstants.AdminCookieName;
            options.Cookie.HttpOnly = true;                              // not readable from JavaScript
            options.Cookie.SameSite = SameSiteMode.Lax;                  // not sent on cross-site POSTs (CSRF)
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Secure whenever served over HTTPS
            options.ExpireTimeSpan = AdminAuthenticationDefaults.SessionLifetime;
            options.SlidingExpiration = true;

            // This is an API: answer with status codes instead of redirecting to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

    /// <summary>Slows down password guessing: a few attempts per client IP per minute, then 429.</summary>
    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AdminAuthenticationDefaults.LoginRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = AdminAuthenticationDefaults.LoginAttemptsPerWindow,
                        Window = AdminAuthenticationDefaults.LoginWindow,
                        QueueLimit = 0,
                    }));
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
        });

    /// <summary>Logs a warning while the example password from <c>.env.example</c> is still configured.</summary>
    public static void WarnIfExampleAdminPassword(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<AdminOptions>>().Value;
        if (options.Password == AdminOptions.ExamplePassword)
        {
            app.Logger.LogWarning(
                "The admin password is still the example value from .env.example. Change Admin__Password.");
        }
    }
}
