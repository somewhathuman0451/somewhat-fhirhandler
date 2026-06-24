using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public sealed class FhirBundleOptions
{
    private readonly Dictionary<string, List<Func<Resource, IServiceProvider, CancellationToken, Task>>> _handlers = new(StringComparer.OrdinalIgnoreCase);

    public string RoutePrefix { get; set; } = "/fhir/bundle";

    public FhirBundleOptions AddResource<TResource>(Action<TResource> handler)
        where TResource : Resource
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddResource<TResource>((resource, _, _) =>
        {
            handler(resource);
            return Task.CompletedTask;
        });
    }

    public FhirBundleOptions AddResource<TResource>(Func<TResource, Task> handler)
        where TResource : Resource
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddResource<TResource>((resource, _, _) => handler(resource));
    }

    public FhirBundleOptions AddResource<TResource>(Func<TResource, CancellationToken, Task> handler)
        where TResource : Resource
    {
        ArgumentNullException.ThrowIfNull(handler);
        return AddResource<TResource>((resource, _, cancellationToken) => handler(resource, cancellationToken));
    }

    public FhirBundleOptions AddResource<TResource>(Func<TResource, IServiceProvider, CancellationToken, Task> handler)
        where TResource : Resource
    {
        ArgumentNullException.ThrowIfNull(handler);

        var resourceTypeName = ModelInfo.GetFhirTypeNameForType(typeof(TResource)) ?? typeof(TResource).Name;

        if (!_handlers.TryGetValue(resourceTypeName, out var pipeline))
        {
            pipeline = new List<Func<Resource, IServiceProvider, CancellationToken, Task>>();
            _handlers[resourceTypeName] = pipeline;
        }

        pipeline.Add((resource, serviceProvider, cancellationToken) =>
        {
            if (resource is not TResource typedResource)
            {
                throw new InvalidOperationException($"Handler for '{resourceTypeName}' received '{resource.TypeName}'.");
            }

            return handler(typedResource, serviceProvider, cancellationToken);
        });

        return this;
    }

    internal async Task<bool> DispatchAsync(Resource resource, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var resourceTypeName = resource.TypeName;

        if (!_handlers.TryGetValue(resourceTypeName, out var pipeline))
        {
            return false;
        }

        foreach (var handler in pipeline)
        {
            await handler(resource, serviceProvider, cancellationToken);
        }

        return true;
    }
}
