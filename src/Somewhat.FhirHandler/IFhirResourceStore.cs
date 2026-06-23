using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public interface IFhirResourceStore
{
    Task<IReadOnlyCollection<Resource>> ListAsync(string resourceType, CancellationToken cancellationToken = default);

    Task<Resource?> GetAsync(string resourceType, string id, CancellationToken cancellationToken = default);

    Task<Resource> CreateAsync(Resource resource, CancellationToken cancellationToken = default);

    Task<Resource> UpdateAsync(string resourceType, string id, Resource resource, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string resourceType, string id, CancellationToken cancellationToken = default);
}
