using System.Collections.Concurrent;
using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public sealed class InMemoryFhirResourceStore : IFhirResourceStore
{
    private const string NonPatientCentricPartition = "__nonpatient__";

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, ConcurrentDictionary<string, Resource>>> _resourceIndex = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyCollection<Resource>> ListAsync(string resourceType, CancellationToken cancellationToken = default)
    {
        return ListAsync(NonPatientCentricPartition, resourceType, cancellationToken);
    }

    public Task<Resource?> GetAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        return GetAsync(NonPatientCentricPartition, resourceType, id, cancellationToken);
    }

    public Task<Resource> CreateAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        return CreateAsync(NonPatientCentricPartition, resource, cancellationToken);
    }

    public Task<Resource> UpdateAsync(string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
    {
        return UpdateAsync(NonPatientCentricPartition, resourceType, id, resource, cancellationToken);
    }

    public Task<bool> DeleteAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        return DeleteAsync(NonPatientCentricPartition, resourceType, id, cancellationToken);
    }

    public Task<IReadOnlyCollection<Resource>> ListAsync(string patientId, string resourceType, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(patientId, resourceType);
        IReadOnlyCollection<Resource> resources = byId.Values.ToArray();
        return Task.FromResult(resources);
    }

    public Task<Resource?> GetAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(patientId, resourceType);
        byId.TryGetValue(id, out var resource);
        return Task.FromResult(resource);
    }

    public Task<Resource> CreateAsync(string patientId, Resource resource, CancellationToken cancellationToken = default)
    {
        var typeName = resource.TypeName;
        var byId = GetBucket(patientId, typeName);

        var id = string.IsNullOrWhiteSpace(resource.Id) ? Guid.NewGuid().ToString("N") : resource.Id;
        resource.Id = id;

        if (!byId.TryAdd(id, resource))
        {
            throw new InvalidOperationException($"A {typeName} with id '{id}' already exists.");
        }

        return Task.FromResult(resource);
    }

    public Task<Resource> UpdateAsync(string patientId, string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(patientId, resourceType);
        resource.Id = id;

        byId.AddOrUpdate(id, resource, (_, _) => resource);
        return Task.FromResult(resource);
    }

    public Task<bool> DeleteAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
    {
        var byId = GetBucket(patientId, resourceType);
        var deleted = byId.TryRemove(id, out _);
        return Task.FromResult(deleted);
    }

    private ConcurrentDictionary<string, Resource> GetBucket(string patientId, string resourceType)
    {
        var normalizedPatientId = NormalizePatientId(patientId);
        var byType = _resourceIndex.GetOrAdd(normalizedPatientId, _ => new ConcurrentDictionary<string, ConcurrentDictionary<string, Resource>>(StringComparer.OrdinalIgnoreCase));
        return byType.GetOrAdd(resourceType, _ => new ConcurrentDictionary<string, Resource>(StringComparer.OrdinalIgnoreCase));
    }

    private static string NormalizePatientId(string patientId)
    {
        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new ArgumentException("Patient id is required.", nameof(patientId));
        }

        return patientId.Trim();
    }
}
