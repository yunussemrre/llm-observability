using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace LlmObservability.Server.Auth;

/// <summary>Dashboard login, logout and "who am I" (ADR 0005).</summary>
internal static class AdminAuthEndpoints
{
    private const string InvalidCredentials = "Invalid username or password.";

    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", LoginAsync)
            .RequireRateLimiting(AdminAuthenticationDefaults.LoginRateLimitPolicy)
            .WithSummary("Sign in as the dashboard admin")
            .WithDescription("Sets an HttpOnly session cookie. Attempts are rate-limited per client.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status429TooManyRequests);

        // Cast: a method taking only HttpContext would otherwise bind as a RequestDelegate and drop the result.
        group.MapPost("/logout", (Delegate)LogoutAsync)
            .WithSummary("Sign out")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", (ClaimsPrincipal user) => new AdminInfoResponse(user.Identity!.Name!))
            .RequireAuthorization(AdminAuthenticationDefaults.Policy)
            .WithSummary("The signed-in admin")
            .Produces<AdminInfoResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, IOptions<AdminOptions> options, HttpContext http)
    {
        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "'username' and 'password' are required.");
        }

        // Same answer for a wrong username and a wrong password, so usernames can't be probed.
        if (!options.Value.Matches(request.Username, request.Password))
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, detail: InvalidCredentials);
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, options.Value.Username)], AdminAuthenticationDefaults.Scheme);
        await http.SignInAsync(
            AdminAuthenticationDefaults.Scheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true }); // survives a browser restart until it expires
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(AdminAuthenticationDefaults.Scheme);
        return Results.NoContent();
    }
}

internal sealed record LoginRequest(string? Username, string? Password);

internal sealed record AdminInfoResponse(string Username);
