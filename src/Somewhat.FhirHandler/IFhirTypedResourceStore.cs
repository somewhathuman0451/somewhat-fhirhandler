using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public interface IFhirTypedResourceStore<TResource>
    where TResource : Resource
{
    Task<IReadOnlyCollection<TResource>> ListAsync(CancellationToken cancellationToken = default);

    Task<TResource?> GetAsync(string id, CancellationToken cancellationToken = default);

    Task<TResource> CreateAsync(TResource resource, CancellationToken cancellationToken = default);

    Task<TResource> UpdateAsync(string id, TResource resource, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
