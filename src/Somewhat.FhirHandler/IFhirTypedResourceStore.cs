using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public interface IFhirTypedResourceStore<TResource>
    where TResource : Resource
{
    Task<IReadOnlyCollection<TResource>> ListAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped listing is not supported by this store.");
    }

    Task<TResource?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped reads are not supported by this store.");
    }

    Task<TResource> CreateAsync(TResource resource, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped creates are not supported by this store.");
    }

    Task<TResource> UpdateAsync(string id, TResource resource, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped updates are not supported by this store.");
    }

    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped deletes are not supported by this store.");
    }

    Task<IReadOnlyCollection<TResource>> ListAsync(string patientId, CancellationToken cancellationToken = default)
    {
        return ListAsync(cancellationToken);
    }

    Task<TResource?> GetAsync(string patientId, string id, CancellationToken cancellationToken = default)
    {
        return GetAsync(id, cancellationToken);
    }

    Task<TResource> CreateAsync(string patientId, TResource resource, CancellationToken cancellationToken = default)
    {
        return CreateAsync(resource, cancellationToken);
    }

    Task<TResource> UpdateAsync(string patientId, string id, TResource resource, CancellationToken cancellationToken = default)
    {
        return UpdateAsync(id, resource, cancellationToken);
    }

    Task<bool> DeleteAsync(string patientId, string id, CancellationToken cancellationToken = default)
    {
        return DeleteAsync(id, cancellationToken);
    }
}
