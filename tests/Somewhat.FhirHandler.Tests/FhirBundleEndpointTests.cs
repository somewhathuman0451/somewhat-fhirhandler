using System.Net;
using System.Net.Http.Json;
using System.Text;
using Somewhat.FhirHandler;
using Hl7.Fhir.Model;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler.Tests;

public sealed class FhirBundleEndpointTests
{
    [Fact]
    public async Task MapFhirBundle_Dispatches_To_Typed_Handlers()
    {
        var organizationCalls = 0;
        var patientCalls = 0;

        await using var harness = await TestHarness.CreateAsync(cfg =>
        {
            cfg.AddResource<Organization>(_ => organizationCalls++);
            cfg.AddResource<Patient>(_ =>
            {
                patientCalls++;
                return Task.CompletedTask;
            });
        });

        const string payload = """
        {
          "resourceType": "Bundle",
          "type": "collection",
          "entry": [
            {
              "resource": {
                "resourceType": "Organization",
                "id": "org-1",
                "name": "Acme Health"
              }
            },
            {
              "resource": {
                "resourceType": "Patient",
                "id": "pat-1"
              }
            }
          ]
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/bundle",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var summary = await response.Content.ReadFromJsonAsync<FhirBundleDispatchSummary>();
        Assert.NotNull(summary);
        Assert.Equal(2, summary.TotalEntries);
        Assert.Equal(2, summary.ProcessedEntries);
        Assert.Equal(0, summary.SkippedEntries);
        Assert.Empty(summary.UnhandledResourceTypes);
        Assert.Equal(1, organizationCalls);
        Assert.Equal(1, patientCalls);
    }

    [Fact]
    public async Task MapFhirBundle_Reports_Unhandled_Resource_Types()
    {
        var organizationCalls = 0;

        await using var harness = await TestHarness.CreateAsync(cfg =>
        {
            cfg.AddResource<Organization>(_ => organizationCalls++);
        });

        const string payload = """
        {
          "resourceType": "Bundle",
          "type": "collection",
          "entry": [
            {
              "resource": {
                "resourceType": "Organization",
                "id": "org-1",
                "name": "Acme Health"
              }
            },
            {
              "resource": {
                "resourceType": "Practitioner",
                "id": "pract-1"
              }
            }
          ]
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/bundle",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var summary = await response.Content.ReadFromJsonAsync<FhirBundleDispatchSummary>();
        Assert.NotNull(summary);
        Assert.Equal(2, summary.TotalEntries);
        Assert.Equal(1, summary.ProcessedEntries);
        Assert.Equal(1, summary.SkippedEntries);
        Assert.Contains("Practitioner", summary.UnhandledResourceTypes);
        Assert.Equal(1, organizationCalls);
    }

    [Fact]
    public async Task MapFhirBundle_Returns_BadRequest_For_Entry_Without_Resource()
    {
        await using var harness = await TestHarness.CreateAsync(_ =>
        {
        });

        const string payload = """
        {
          "resourceType": "Bundle",
          "type": "collection",
          "entry": [
            {
            }
          ]
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/bundle",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Invalid bundle payload", problem.Title);
    }

    [Fact]
    public async Task MapFhirBundle_Returns_BadRequest_For_Invalid_Bundle_Payload()
    {
        await using var harness = await TestHarness.CreateAsync(_ =>
        {
        });

        const string payload = """
        {
          "resourceType": "Patient",
          "id": "not-a-bundle"
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/bundle",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Invalid bundle payload", problem.Title);
    }

    [Fact]
    public async Task MapFhirBundle_Invokes_All_Handlers_For_Same_Resource_Type()
    {
        var firstCalls = 0;
        var secondCalls = 0;

        await using var harness = await TestHarness.CreateAsync(cfg =>
        {
            cfg.AddResource<Organization>(_ => firstCalls++);
            cfg.AddResource<Organization>(_ => secondCalls++);
        });

        const string payload = """
        {
          "resourceType": "Bundle",
          "type": "collection",
          "entry": [
            {
              "resource": {
                "resourceType": "Organization",
                "id": "org-1",
                "name": "Acme Health"
              }
            }
          ]
        }
        """;

        using var response = await harness.Client.PostAsync(
            "/fhir/bundle",
            new StringContent(payload, Encoding.UTF8, "application/fhir+json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(1, firstCalls);
        Assert.Equal(1, secondCalls);
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        public required WebApplication App { get; init; }

        public required HttpClient Client { get; init; }

        public static async Task<TestHarness> CreateAsync(Action<FhirBundleOptions> configure)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();

            var app = builder.Build();
            app.MapFhirBundle("bundle", configure);
            await app.StartAsync();

            return new TestHarness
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
}
