namespace LlmObservability.Server.Auth;

internal static class AdminAuthenticationDefaults
{
    /// <summary>Cookie authentication scheme for the dashboard admin.</summary>
    public const string Scheme = "AdminCookie";

    /// <summary>Authorization policy for dashboard endpoints (query, settings): a valid admin session cookie.</summary>
    public const string Policy = "Admin";

    /// <summary>Rate limiter policy for <c>POST /api/v1/auth/login</c>.</summary>
    public const string LoginRateLimitPolicy = "AdminLogin";

    /// <summary>Login attempts allowed per client IP and <see cref="LoginWindow"/>.</summary>
    public const int LoginAttemptsPerWindow = 5;

    public static readonly TimeSpan LoginWindow = TimeSpan.FromMinutes(1);

    /// <summary>Session length; each request in the second half of it renews the cookie (sliding).</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);
}
