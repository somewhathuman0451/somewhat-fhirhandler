using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public sealed class TypedFhirResourceStore<TResource> : IFhirTypedResourceStore<TResource>
    where TResource : Resource
{
    private readonly IFhirResourceStore _innerStore;
    private readonly string _resourceTypeName;

    public TypedFhirResourceStore(IFhirResourceStore innerStore)
    {
        _innerStore = innerStore;
        _resourceTypeName = ModelInfo.GetFhirTypeNameForType(typeof(TResource)) ?? typeof(TResource).Name;
    }

    public async Task<IReadOnlyCollection<TResource>> ListAsync(string patientId, CancellationToken cancellationToken = default)
    {
        var resources = await _innerStore.ListAsync(patientId, _resourceTypeName, cancellationToken);
        return resources.OfType<TResource>().ToArray();
    }

    public async Task<IReadOnlyCollection<TResource>> ListAsync(CancellationToken cancellationToken = default)
    {
        var resources = await _innerStore.ListAsync(_resourceTypeName, cancellationToken);
        return resources.OfType<TResource>().ToArray();
    }

    public async Task<TResource?> GetAsync(string patientId, string id, CancellationToken cancellationToken = default)
    {
        var resource = await _innerStore.GetAsync(patientId, _resourceTypeName, id, cancellationToken);
        return resource as TResource;
    }

    public async Task<TResource?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var resource = await _innerStore.GetAsync(_resourceTypeName, id, cancellationToken);
        return resource as TResource;
    }

    public async Task<TResource> CreateAsync(string patientId, TResource resource, CancellationToken cancellationToken = default)
    {
        resource.Id ??= Guid.NewGuid().ToString("N");
        var created = await _innerStore.CreateAsync(patientId, resource, cancellationToken);

        if (created is not TResource typed)
        {
            throw new InvalidOperationException($"Created resource is not of type '{typeof(TResource).Name}'.");
        }

        return typed;
    }

    public async Task<TResource> CreateAsync(TResource resource, CancellationToken cancellationToken = default)
    {
        resource.Id ??= Guid.NewGuid().ToString("N");
        var created = await _innerStore.CreateAsync(resource, cancellationToken);

        if (created is not TResource typed)
        {
            throw new InvalidOperationException($"Created resource is not of type '{typeof(TResource).Name}'.");
        }

        return typed;
    }

    public async Task<TResource> UpdateAsync(string patientId, string id, TResource resource, CancellationToken cancellationToken = default)
    {
        var updated = await _innerStore.UpdateAsync(patientId, _resourceTypeName, id, resource, cancellationToken);

        if (updated is not TResource typed)
        {
            throw new InvalidOperationException($"Updated resource is not of type '{typeof(TResource).Name}'.");
        }

        return typed;
    }

    public async Task<TResource> UpdateAsync(string id, TResource resource, CancellationToken cancellationToken = default)
    {
        var updated = await _innerStore.UpdateAsync(_resourceTypeName, id, resource, cancellationToken);

        if (updated is not TResource typed)
        {
            throw new InvalidOperationException($"Updated resource is not of type '{typeof(TResource).Name}'.");
        }

        return typed;
    }

    public Task<bool> DeleteAsync(string patientId, string id, CancellationToken cancellationToken = default)
    {
        return _innerStore.DeleteAsync(patientId, _resourceTypeName, id, cancellationToken);
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        return _innerStore.DeleteAsync(_resourceTypeName, id, cancellationToken);
    }
}
