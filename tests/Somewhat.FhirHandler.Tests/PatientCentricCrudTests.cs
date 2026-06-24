using System.Net;
using System.Net.Http.Json;
using System.Text;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler.Tests;

public sealed class PatientCentricCrudTests
{
    [Fact]
    public async Task MapFhirCrudEndpoints_Create_Passes_PatientId_To_Store()
    {
        var recordingStore = new RecordingFhirResourceStore();

        await using var harness = await CrudHarness.CreateDynamicAsync(recordingStore);

        const string payload = """
        {
          "resourceType": "Patient",
          "id": "resource-123"
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/patient/patient-abc/Patient",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("patient-abc", recordingStore.LastCreatePatientId);
        Assert.Equal("Patient", recordingStore.LastCreateResourceType);
        Assert.Equal("/fhir/patient/patient-abc/Patient/resource-123", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task InMemoryStore_Isolated_By_PatientId()
    {
        var store = new InMemoryFhirResourceStore();

        var patientAResource = new Observation { Id = "obs-1", Status = ObservationStatus.Final };
        var patientBResource = new Observation { Id = "obs-1", Status = ObservationStatus.Amended };

        await store.CreateAsync("patient-a", patientAResource);
        await store.CreateAsync("patient-b", patientBResource);

        var a = await store.GetAsync("patient-a", "Observation", "obs-1");
        var b = await store.GetAsync("patient-b", "Observation", "obs-1");

        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.IsType<Observation>(a);
        Assert.IsType<Observation>(b);
        Assert.Equal(ObservationStatus.Final, ((Observation)a).Status);
        Assert.Equal(ObservationStatus.Amended, ((Observation)b).Status);
    }

    [Fact]
    public async Task MapFhirCrudEndpointsOfT_Uses_PatientCentric_Route()
    {
        await using var harness = await CrudHarness.CreateTypedAsync();

        var patient = new Patient
        {
            Id = "pat-typed-1",
            Name =
            {
                new HumanName { Family = "Doe" }
            }
        };

        var serializer = new FhirJsonSerializer();
        using var response = await harness.Client.PostAsync(
            "/fhir/patient/patient-typed/Patient",
            new StringContent(serializer.SerializeToString(patient), Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/fhir/patient/patient-typed/Patient/pat-typed-1", response.Headers.Location?.ToString());

        var fetched = await harness.Client.GetAsync("/fhir/patient/patient-typed/Patient/pat-typed-1");
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
    }

    [Fact]
    public async Task MapFhirCrudEndpoints_Create_Also_Supports_NonPatientCentric_Path()
    {
        var recordingStore = new RecordingFhirResourceStore();

        await using var harness = await CrudHarness.CreateDynamicAsync(recordingStore);

        const string payload = """
        {
          "resourceType": "Patient",
          "id": "nonpatient-123"
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/Patient",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Patient", recordingStore.LastNonPatientCreateResourceType);
        Assert.Equal("/fhir/Patient/nonpatient-123", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task MapFhirCrudEndpoints_Can_Map_Only_NonPatientCentric_Routes()
    {
        var recordingStore = new RecordingFhirResourceStore();
        await using var harness = await CrudHarness.CreateDynamicAsync(
            recordingStore,
            options =>
            {
                options.MapPatientCentricRoutes = false;
                options.MapNonPatientCentricRoutes = true;
            });

        using var nonPatientResponse = await harness.Client.GetAsync("/fhir/Patient");
        using var patientResponse = await harness.Client.GetAsync("/fhir/patient/p1/Patient");

        Assert.Equal(HttpStatusCode.OK, nonPatientResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, patientResponse.StatusCode);
    }

    [Fact]
    public async Task MapFhirCrudEndpoints_Can_Map_Only_PatientCentric_Routes()
    {
        var recordingStore = new RecordingFhirResourceStore();
        await using var harness = await CrudHarness.CreateDynamicAsync(
            recordingStore,
            options =>
            {
                options.MapPatientCentricRoutes = true;
                options.MapNonPatientCentricRoutes = false;
            });

        using var nonPatientResponse = await harness.Client.GetAsync("/fhir/Patient");
        using var patientResponse = await harness.Client.GetAsync("/fhir/patient/p1/Patient");

        Assert.Equal(HttpStatusCode.NotFound, nonPatientResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, patientResponse.StatusCode);
    }

    [Fact]
    public async Task MapFhirCrudEndpointsOfT_Also_Supports_NonPatientCentric_Route()
    {
        await using var harness = await CrudHarness.CreateTypedAsync();

        var patient = new Patient
        {
            Id = "pat-nonpatient-typed",
            Name =
            {
                new HumanName { Family = "Smith" }
            }
        };

        var serializer = new FhirJsonSerializer();
        using var response = await harness.Client.PostAsync(
            "/fhir/Patient",
            new StringContent(serializer.SerializeToString(patient), Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/fhir/Patient/pat-nonpatient-typed", response.Headers.Location?.ToString());
    }

    private sealed class CrudHarness : IAsyncDisposable
    {
        public required WebApplication App { get; init; }

        public required HttpClient Client { get; init; }

        public static async Task<CrudHarness> CreateDynamicAsync(RecordingFhirResourceStore store, Action<FhirCrudApiOptions>? configure = null)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton<IFhirResourceStore>(store);

            var app = builder.Build();
            app.MapFhirCrudEndpoints("crud", options =>
            {
                options.RoutePrefix = "/fhir";
                configure?.Invoke(options);
            });
            await app.StartAsync();

            return new CrudHarness
            {
                App = app,
                Client = app.GetTestClient()
            };
        }

        public static async Task<CrudHarness> CreateTypedAsync(Action<FhirCrudApiOptions>? configure = null)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddFhirHandler<InMemoryFhirResourceStore>();

            var app = builder.Build();
            app.MapFhirCrudEndpoints<Patient>(options =>
            {
                options.RoutePrefix = "/fhir";
                configure?.Invoke(options);
            });
            await app.StartAsync();

            return new CrudHarness
            {
                App = app,
                Client = app.GetTestClient()
            };
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.StopAsync();
            await App.DisposeAsync();
        }
    }

    private sealed class RecordingFhirResourceStore : IFhirResourceStore
    {
        public string? LastCreatePatientId { get; private set; }

        public string? LastCreateResourceType { get; private set; }

        public string? LastNonPatientCreateResourceType { get; private set; }

        public Task<IReadOnlyCollection<Resource>> ListAsync(string resourceType, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyCollection<Resource>>(Array.Empty<Resource>());
        }

        public Task<Resource?> GetAsync(string resourceType, string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Resource?>(null);
        }

        public Task<Resource> CreateAsync(Resource resource, CancellationToken cancellationToken = default)
        {
            LastNonPatientCreateResourceType = resource.TypeName;
            return Task.FromResult(resource);
        }

        public Task<Resource> UpdateAsync(string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(resource);
        }

        public Task<bool> DeleteAsync(string resourceType, string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }

        public Task<IReadOnlyCollection<Resource>> ListAsync(string patientId, string resourceType, CancellationToken cancellationToken = default)
        {
            return ListAsync(resourceType, cancellationToken);
        }

        public Task<Resource?> GetAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
        {
            return GetAsync(resourceType, id, cancellationToken);
        }

        public Task<Resource> CreateAsync(string patientId, Resource resource, CancellationToken cancellationToken = default)
        {
            LastCreatePatientId = patientId;
            LastCreateResourceType = resource.TypeName;
            return Task.FromResult(resource);
        }

        public Task<Resource> UpdateAsync(string patientId, string resourceType, string id, Resource resource, CancellationToken cancellationToken = default)
        {
            return UpdateAsync(resourceType, id, resource, cancellationToken);
        }

        public Task<bool> DeleteAsync(string patientId, string resourceType, string id, CancellationToken cancellationToken = default)
        {
            return DeleteAsync(resourceType, id, cancellationToken);
        }
    }
}
