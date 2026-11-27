using System.Reflection;
using Microsoft.OpenApi;

namespace housing_scheme_tracker_backend.OpenApi;

/// <summary>
/// Swagger UI at <c>/api/docs</c> and the OpenAPI document at <c>/api/docs/v1/swagger.json</c>
/// (TSD §7.2). Available in every environment.
/// </summary>
public static class ApiDocs
{
    public const String RoutePrefix = "api/docs";

    public static IServiceCollection AddApiDocs(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Housing Scheme Tracker API",
                Version = "v1",
                Description = "REST API described in the FSD, §10.",
            });

            String xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            String xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath);
            }
        });

        return services;
    }

    public static WebApplication UseApiDocs(this WebApplication app)
    {
        app.UseSwagger(options => options.RouteTemplate = $"{RoutePrefix}/{{documentName}}/swagger.json");
        app.UseSwaggerUI(options =>
        {
            options.RoutePrefix = RoutePrefix;
            options.DocumentTitle = "Housing Scheme Tracker API";
            options.SwaggerEndpoint($"/{RoutePrefix}/v1/swagger.json", "Housing Scheme Tracker API v1");
        });

        return app;
    }
}
