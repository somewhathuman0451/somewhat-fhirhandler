using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public interface IFhirResourceStore
{
    Task<IReadOnlyCollection<Resource>> ListAsync(string resourceType, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped listing is not supported by this store.");
    }

    Task<Resource?> GetAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped reads are not supported by this store.");
    }

    Task<Resource> CreateAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped creates are not supported by this store.");
    }

    Task<Resource> UpdateAsync(string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped updates are not supported by this store.");
    }

    Task<bool> DeleteAsync(string resourceType, string id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Non-patient-scoped deletes are not supported by this store.");
    }

    Task<IReadOnlyCollection<Resource>> ListAsync(string patientId, string resourceType, CancellationToken cancellationToken = default)
    {
        return ListAsync(resourceType, cancellationToken);
    }

    Task<Resource?> GetAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
    {
        return GetAsync(resourceType, id, cancellationToken);
    }

    Task<Resource> CreateAsync(string patientId, Resource resource, CancellationToken cancellationToken = default)
    {
        return CreateAsync(resource, cancellationToken);
    }

    Task<Resource> UpdateAsync(string patientId, string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
    {
        return UpdateAsync(resourceType, id, resource, cancellationToken);
    }

    Task<bool> DeleteAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
    {
        return DeleteAsync(resourceType, id, cancellationToken);
    }
}
