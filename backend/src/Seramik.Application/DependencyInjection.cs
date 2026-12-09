using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Catalog;

namespace Seramik.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<ICatalogService, CatalogService>();
        return services;
    }
}
