using LlmObservability.Server.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace LlmObservability.Server.OpenApi;

/// <summary>
/// OpenAPI document (<c>/openapi/v1.json</c>) and the Scalar UI (<c>/scalar</c>). On in every environment:
/// the API is a public contract for SDK authors and contains no secrets.
/// </summary>
internal static class ApiDocumentationExtensions
{
    private static readonly Dictionary<string, string> SchemeByPolicy = new()
    {
        [ApiKeyAuthenticationDefaults.Policy] = ApiKeyAuthenticationDefaults.Scheme,
        [AdminAuthenticationDefaults.Policy] = AdminAuthenticationDefaults.Scheme,
    };

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = $"{ServerConstants.DisplayName} API";
                document.Info.Description = "Ingestion and query API. SDKs authenticate with a project API key.";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[ApiKeyAuthenticationDefaults.Scheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = ServerConstants.ApiKeyHeader,
                    Description = $"Project API key (starts with `{ServerConstants.ApiKeyPrefix}`).",
                };
                document.Components.SecuritySchemes[AdminAuthenticationDefaults.Scheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Cookie,
                    Name = ServerConstants.AdminCookieName,
                    Description = "Dashboard session cookie, set by `POST /api/v1/auth/login`.",
                };
                return Task.CompletedTask;
            });

            // Mark exactly the endpoints that require a scheme, so the UI sends credentials only there.
            options.AddOperationTransformer((operation, context, _) =>
            {
                var policies = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<IAuthorizeData>()
                    .Select(a => a.Policy);
                foreach (var policy in policies)
                {
                    if (policy is not null && SchemeByPolicy.TryGetValue(policy, out var scheme))
                    {
                        operation.Security ??= [];
                        operation.Security.Add(new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference(scheme, context.Document)] = [],
                        });
                    }
                }

                return Task.CompletedTask;
            });
        });

    public static WebApplication MapApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi();
        app.MapScalarApiReference(options => options
            .WithTitle($"{ServerConstants.DisplayName} API")
            .AddPreferredSecuritySchemes([ApiKeyAuthenticationDefaults.Scheme]));
        return app;
    }
}
