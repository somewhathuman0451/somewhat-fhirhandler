using System.Collections.Concurrent;
using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public sealed class InMemoryFhirResourceStore : IFhirResourceStore
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, Resource>> _resourceIndex = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyCollection<Resource>> ListAsync(string resourceType, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(resourceType);
        IReadOnlyCollection<Resource> resources = byId.Values.ToArray();
        return Task.FromResult(resources);
    }

    public Task<Resource?> GetAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(resourceType);
        byId.TryGetValue(id, out var resource);
        return Task.FromResult(resource);
    }

    public Task<Resource> CreateAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        var typeName = resource.TypeName;
        var byId = GetBucket(typeName);

        var id = string.IsNullOrWhiteSpace(resource.Id) ? Guid.NewGuid().ToString("N") : resource.Id;
        resource.Id = id;

        if (!byId.TryAdd(id, resource))
        {
            throw new InvalidOperationException($"A {typeName} with id '{id}' already exists.");
        }

        return Task.FromResult(resource);
    }

    public Task<Resource> UpdateAsync(string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(resourceType);
        resource.Id = id;

        byId.AddOrUpdate(id, resource, (_, _) => resource);
        return Task.FromResult(resource);
    }

    public Task<bool> DeleteAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(resourceType);
        var deleted = byId.TryRemove(id, out _);
        return Task.FromResult(deleted);
    }

    private ConcurrentDictionary<string, Resource> GetBucket(string resourceType)
    {
        return _resourceIndex.GetOrAdd(resourceType, _ => new ConcurrentDictionary<string, Resource>(StringComparer.OrdinalIgnoreCase));
    }
}
