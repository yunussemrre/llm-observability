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
                return Task.CompletedTask;
            });

            // Mark exactly the endpoints that require an API key, so the UI sends the header only there.
            options.AddOperationTransformer((operation, context, _) =>
            {
                var requiresApiKey = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<IAuthorizeData>()
                    .Any(a => a.Policy == ApiKeyAuthenticationDefaults.Policy);
                if (requiresApiKey)
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(ApiKeyAuthenticationDefaults.Scheme, context.Document)] = [],
                    });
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
