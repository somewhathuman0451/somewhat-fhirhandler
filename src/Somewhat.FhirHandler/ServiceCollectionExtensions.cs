using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Somewhat.FhirHandler;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFhirHandler<TStore>(this IServiceCollection services)
        where TStore : class, IFhirResourceStore
    {
        services.AddSingleton<IFhirResourceStore, TStore>();
        services.TryAddTransient(typeof(IFhirTypedResourceStore<>), typeof(TypedFhirResourceStore<>));
        return services;
    }
}
