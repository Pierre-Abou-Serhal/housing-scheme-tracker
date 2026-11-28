using Common.Settings;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace housing_scheme_tracker_bal;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the business layer and, through it, the data layer, so the API never
    /// needs to know about the dal.
    /// </summary>
    public static IServiceCollection AddBal(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDal(configuration);

        services.Configure<AuthSettings>(configuration.GetSection(AuthSettings.SectionName));

        services.AddSingleton<PasswordHashing>();
        services.AddScoped<AuditService>();
        services.AddScoped<AuthService>();
        services.AddScoped<OperatorService>();
        services.AddScoped<SchemeService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ExportService>();
        services.AddScoped<UserService>();

        return services;
    }
}
