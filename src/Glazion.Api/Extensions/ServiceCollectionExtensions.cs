using Glazion.Api.Middleware;
using Microsoft.Extensions.DependencyInjection;

namespace Glazion.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddExceptionHandler<ProblemDetailsExceptionHandler>();
        return services;
    }
}
