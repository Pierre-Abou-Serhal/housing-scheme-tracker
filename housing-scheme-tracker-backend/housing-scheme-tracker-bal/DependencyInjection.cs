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

        return services;
    }
}
