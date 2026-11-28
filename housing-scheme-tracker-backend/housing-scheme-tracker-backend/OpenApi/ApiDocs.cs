using System.Reflection;
using housing_scheme_tracker_backend.Security;
using Microsoft.OpenApi;

namespace housing_scheme_tracker_backend.OpenApi;

/// <summary>
/// Swagger UI at <c>/api/docs</c> and the OpenAPI document at <c>/api/docs/v1/swagger.json</c>
/// (TSD §7.2). Available in every environment.
/// </summary>
/// <remarks>
/// To call user endpoints from Swagger UI: call <c>POST /api/v1/auth/sign-in</c> (the browser keeps the
/// session cookie), then paste the returned <c>csrfToken</c> into <b>Authorize → csrf</b>. For the operator
/// API, paste the operator key into <b>Authorize → operator</b>.
/// </remarks>
public static class ApiDocs
{
    public const String RoutePrefix = "api/docs";
    private const String CsrfScheme = "csrf";
    private const String OperatorScheme = "operator";

    public static IServiceCollection AddApiDocs(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Housing Scheme Tracker API",
                Version = "v1",
                Description =
                    "REST API described in the FSD, §10. Sign in with POST /api/v1/auth/sign-in, then paste the " +
                    "returned csrfToken into Authorize → csrf. Operator calls need the operator key in Authorize → operator.",
            });

            options.AddSecurityDefinition(CsrfScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = SessionCookie.CsrfHeaderName,
                Description = "The csrfToken returned by sign-in or GET /api/v1/auth/me.",
            });

            options.AddSecurityDefinition(OperatorScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "The platform operator key (operator endpoints only).",
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(CsrfScheme, document)] = [],
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(OperatorScheme, document)] = [],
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
            options.EnablePersistAuthorization();
        });

        return app;
    }
}
