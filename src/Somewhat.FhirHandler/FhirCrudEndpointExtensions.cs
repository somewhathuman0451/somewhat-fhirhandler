using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Task = System.Threading.Tasks.Task;
using Somewhat.Auth;

namespace Somewhat.FhirHandler;

public static class FhirCrudEndpointExtensions
{
    public static IEndpointRouteBuilder MapFhirBundle(
        this IEndpointRouteBuilder endpoints, 
        string actionGroup, 
        Action<FhirBundleOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var options = new FhirBundleOptions();
        configure(options);

        var group = endpoints.MapGroup(options.RoutePrefix.TrimEnd('/'));
        group.WithActionGroup(actionGroup);
        group.MapPost("/", async Task<Results<Ok<FhirBundleDispatchSummary>, BadRequest<ProblemDetails>>> (HttpRequest request, CancellationToken cancellationToken) =>
            {
                Bundle bundle;

                try
                {
                    bundle = await ParseResourceAsync<Bundle>(request, cancellationToken);
                }
                catch (Exception ex)
                {
                    return TypedResults.BadRequest(new ProblemDetails
                    {
                        Title = "Invalid bundle payload",
                        Detail = ex.Message,
                        Status = StatusCodes.Status400BadRequest
                    });
                }

                var totalEntries = bundle.Entry?.Count ?? 0;
                var processedEntries = 0;
                var skippedEntries = 0;
                var unhandledTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (bundle.Entry is not null)
                {
                    foreach (var entry in bundle.Entry)
                    {
                        if (entry.Resource is null)
                        {
                            skippedEntries++;
                            unhandledTypes.Add("(null)");
                            continue;
                        }

                        var wasHandled = await options.DispatchAsync(entry.Resource, request.HttpContext.RequestServices, cancellationToken);

                        if (wasHandled)
                        {
                            processedEntries++;
                            continue;
                        }

                        skippedEntries++;
                        unhandledTypes.Add(entry.Resource.TypeName);
                    }
                }

                var summary = new FhirBundleDispatchSummary
                {
                    TotalEntries = totalEntries,
                    ProcessedEntries = processedEntries,
                    SkippedEntries = skippedEntries,
                    UnhandledResourceTypes = unhandledTypes.OrderBy(static value => value).ToArray()
                };

                return TypedResults.Ok(summary);
            })
            .WithName("DispatchFhirBundle")
            .WithTags("Bundle")
            .Accepts<Bundle>("application/fhir+json")
            .Produces<FhirBundleDispatchSummary>(StatusCodes.Status200OK, "application/json")
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .WithMetadata(new ActionGroupMetadata(actionGroup))
            .WithAction("process");

        return endpoints;
    }

    public static IEndpointRouteBuilder MapFhirCrudEndpoints(
        this IEndpointRouteBuilder endpoints,
        string actionGroup,
        Action<FhirCrudApiOptions>? configure = null)
    {
        var options = new FhirCrudApiOptions();
        configure?.Invoke(options);

        if (!options.MapNonPatientCentricRoutes && !options.MapPatientCentricRoutes)
        {
            throw new InvalidOperationException("At least one CRUD route set must be enabled.");
        }

        var group = endpoints.MapGroup(options.RoutePrefix.TrimEnd('/'));
        group.WithActionGroup(actionGroup);

        if (options.MapPatientCentricRoutes)
        {
            group.MapGet("/patient/{patientId}/{resourceTypeName}", async (string patientId, string resourceTypeName, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resources = await store.ListAsync(patientId, resourceTypeName, cancellationToken);
                return Results.Json(resources);
            }).WithAction("list");

            group.MapGet("/patient/{patientId}/{resourceTypeName}/{resourceId}", async (string patientId, string resourceTypeName, string resourceId, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await store.GetAsync(patientId, resourceTypeName, resourceId, cancellationToken);
                return resource is null ? Results.NotFound() : FhirJson(resource);
            }).WithAction("read");

            group.MapPost("/patient/{patientId}/{resourceTypeName}", async (string patientId, string resourceTypeName, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await ParseResourceAsync(request, cancellationToken);
                if (!TypeMatches(resourceTypeName, resource.TypeName))
                {
                    return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
                }

                var created = await store.CreateAsync(patientId, resource, cancellationToken);
                return Results.Created($"{options.RoutePrefix.TrimEnd('/')}/patient/{patientId}/{resourceTypeName}/{created.Id}", SerializeFhir(created));
            }).WithAction("create");

            group.MapPut("/patient/{patientId}/{resourceTypeName}/{resourceId}", async (string patientId, string resourceTypeName, string resourceId, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await ParseResourceAsync(request, cancellationToken);
                if (!TypeMatches(resourceTypeName, resource.TypeName))
                {
                    return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
                }

                var updated = await store.UpdateAsync(patientId, resourceTypeName, resourceId, resource, cancellationToken);
                return FhirJson(updated);
            }).WithAction("update");

            group.MapDelete("/patient/{patientId}/{resourceTypeName}/{resourceId}", async (string patientId, string resourceTypeName, string resourceId, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var deleted = await store.DeleteAsync(patientId, resourceTypeName, resourceId, cancellationToken);
                return deleted ? Results.NoContent() : Results.NotFound();
            }).WithAction("delete");
        }

        if (options.MapNonPatientCentricRoutes)
        {
            group.MapGet("/{resourceTypeName}", async (string resourceTypeName, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resources = await store.ListAsync(resourceTypeName, cancellationToken);
                return Results.Json(resources);
            }).WithAction("list");

            group.MapGet("/{resourceTypeName}/{resourceId}", async (string resourceTypeName, string resourceId, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await store.GetAsync(resourceTypeName, resourceId, cancellationToken);
                return resource is null ? Results.NotFound() : FhirJson(resource);
            }).WithAction("read");

            group.MapPost("/{resourceTypeName}", async (string resourceTypeName, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await ParseResourceAsync(request, cancellationToken);
                if (!TypeMatches(resourceTypeName, resource.TypeName))
                {
                    return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
                }

                var created = await store.CreateAsync(resource, cancellationToken);
                return Results.Created($"{options.RoutePrefix.TrimEnd('/')}/{resourceTypeName}/{created.Id}", SerializeFhir(created));
            }).WithAction("create");

            group.MapPut("/{resourceTypeName}/{resourceId}", async (string resourceTypeName, string resourceId, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var resource = await ParseResourceAsync(request, cancellationToken);
                if (!TypeMatches(resourceTypeName, resource.TypeName))
                {
                    return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
                }

                var updated = await store.UpdateAsync(resourceTypeName, resourceId, resource, cancellationToken);
                return FhirJson(updated);
            }).WithAction("update");

            group.MapDelete("/{resourceTypeName}/{resourceId}", async (string resourceTypeName, string resourceId, IFhirResourceStore store, CancellationToken cancellationToken) =>
            {
                var deleted = await store.DeleteAsync(resourceTypeName, resourceId, cancellationToken);
                return deleted ? Results.NoContent() : Results.NotFound();
            }).WithAction("delete");
        }

        return endpoints;
    }

    public static IEndpointRouteBuilder MapFhirCrudEndpoints<TResource>(
        this IEndpointRouteBuilder endpoints,
        Action<FhirCrudApiOptions>? configure = null)
        where TResource : Resource
    {
        var options = new FhirCrudApiOptions();
        configure?.Invoke(options);

        if (!options.MapNonPatientCentricRoutes && !options.MapPatientCentricRoutes)
        {
            throw new InvalidOperationException("At least one CRUD route set must be enabled.");
        }

        var routePrefix = options.RoutePrefix.TrimEnd('/');
        var resourceTypeName = ModelInfo.GetFhirTypeNameForType(typeof(TResource)) ?? typeof(TResource).Name;

        if (options.MapPatientCentricRoutes)
        {
            var patientRoute = $"{routePrefix}/patient/{{patientId}}/{resourceTypeName}";
            var group = endpoints.MapGroup(patientRoute).WithTags(resourceTypeName);

            group.MapGet("/", async (string patientId, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resources = await store.ListAsync(patientId, cancellationToken);
                    return TypedResults.Ok(resources);
                })
                .WithName($"List{resourceTypeName}ByPatient")
                .Produces<IReadOnlyCollection<TResource>>(StatusCodes.Status200OK, "application/json");

            group.MapGet("/{resourceId}", async Task<Results<Ok<TResource>, NotFound>> (string patientId, string resourceId, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await store.GetAsync(patientId, resourceId, cancellationToken);
                    return resource is null ? TypedResults.NotFound() : TypedResults.Ok(resource);
                })
                .WithName($"Get{resourceTypeName}ByPatient")
                .Produces<TResource>(StatusCodes.Status200OK, "application/json")
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/", async Task<Results<Created<TResource>, BadRequest<ProblemDetails>>> (string patientId, HttpRequest request, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await ParseResourceAsync<TResource>(request, cancellationToken);

                    if (!TypeMatches(resourceTypeName, resource.TypeName))
                    {
                        return TypedResults.BadRequest(new ProblemDetails
                        {
                            Title = "Invalid resourceType",
                            Detail = $"Expected '{resourceTypeName}' but got '{resource.TypeName}'.",
                            Status = StatusCodes.Status400BadRequest
                        });
                    }

                    var created = await store.CreateAsync(patientId, resource, cancellationToken);
                    return TypedResults.Created($"{routePrefix}/patient/{patientId}/{resourceTypeName}/{created.Id}", created);
                })
                .WithName($"Create{resourceTypeName}ByPatient")
                .Accepts<TResource>("application/fhir+json")
                .Produces<TResource>(StatusCodes.Status201Created, "application/json")
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

            group.MapPut("/{resourceId}", async Task<Results<Ok<TResource>, BadRequest<ProblemDetails>>> (string patientId, string resourceId, HttpRequest request, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await ParseResourceAsync<TResource>(request, cancellationToken);

                    if (!TypeMatches(resourceTypeName, resource.TypeName))
                    {
                        return TypedResults.BadRequest(new ProblemDetails
                        {
                            Title = "Invalid resourceType",
                            Detail = $"Expected '{resourceTypeName}' but got '{resource.TypeName}'.",
                            Status = StatusCodes.Status400BadRequest
                        });
                    }

                    var updated = await store.UpdateAsync(patientId, resourceId, resource, cancellationToken);
                    return TypedResults.Ok(updated);
                })
                .WithName($"Update{resourceTypeName}ByPatient")
                .Accepts<TResource>("application/fhir+json")
                .Produces<TResource>(StatusCodes.Status200OK, "application/json")
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

            group.MapDelete("/{resourceId}", async Task<Results<NoContent, NotFound>> (string patientId, string resourceId, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var deleted = await store.DeleteAsync(patientId, resourceId, cancellationToken);
                    return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
                })
                .WithName($"Delete{resourceTypeName}ByPatient")
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status404NotFound);
        }

        if (options.MapNonPatientCentricRoutes)
        {
            var nonPatientRoute = $"{routePrefix}/{resourceTypeName}";
            var group = endpoints.MapGroup(nonPatientRoute).WithTags(resourceTypeName);

            group.MapGet("/", async (IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resources = await store.ListAsync(cancellationToken);
                    return TypedResults.Ok(resources);
                })
                .WithName($"List{resourceTypeName}")
                .Produces<IReadOnlyCollection<TResource>>(StatusCodes.Status200OK, "application/json");

            group.MapGet("/{resourceId}", async Task<Results<Ok<TResource>, NotFound>> (string resourceId, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await store.GetAsync(resourceId, cancellationToken);
                    return resource is null ? TypedResults.NotFound() : TypedResults.Ok(resource);
                })
                .WithName($"Get{resourceTypeName}")
                .Produces<TResource>(StatusCodes.Status200OK, "application/json")
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/", async Task<Results<Created<TResource>, BadRequest<ProblemDetails>>> (HttpRequest request, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await ParseResourceAsync<TResource>(request, cancellationToken);

                    if (!TypeMatches(resourceTypeName, resource.TypeName))
                    {
                        return TypedResults.BadRequest(new ProblemDetails
                        {
                            Title = "Invalid resourceType",
                            Detail = $"Expected '{resourceTypeName}' but got '{resource.TypeName}'.",
                            Status = StatusCodes.Status400BadRequest
                        });
                    }

                    var created = await store.CreateAsync(resource, cancellationToken);
                    return TypedResults.Created($"{routePrefix}/{resourceTypeName}/{created.Id}", created);
                })
                .WithName($"Create{resourceTypeName}")
                .Accepts<TResource>("application/fhir+json")
                .Produces<TResource>(StatusCodes.Status201Created, "application/json")
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

            group.MapPut("/{resourceId}", async Task<Results<Ok<TResource>, BadRequest<ProblemDetails>>> (string resourceId, HttpRequest request, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var resource = await ParseResourceAsync<TResource>(request, cancellationToken);

                    if (!TypeMatches(resourceTypeName, resource.TypeName))
                    {
                        return TypedResults.BadRequest(new ProblemDetails
                        {
                            Title = "Invalid resourceType",
                            Detail = $"Expected '{resourceTypeName}' but got '{resource.TypeName}'.",
                            Status = StatusCodes.Status400BadRequest
                        });
                    }

                    var updated = await store.UpdateAsync(resourceId, resource, cancellationToken);
                    return TypedResults.Ok(updated);
                })
                .WithName($"Update{resourceTypeName}")
                .Accepts<TResource>("application/fhir+json")
                .Produces<TResource>(StatusCodes.Status200OK, "application/json")
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

            group.MapDelete("/{resourceId}", async Task<Results<NoContent, NotFound>> (string resourceId, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
                {
                    var deleted = await store.DeleteAsync(resourceId, cancellationToken);
                    return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
                })
                .WithName($"Delete{resourceTypeName}")
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status404NotFound);
        }

        return endpoints;
    }

    private static async Task<Resource> ParseResourceAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidOperationException("Request body is required.");
        }

        var parser = new FhirJsonDeserializer();
        var resource = parser.Deserialize<Resource>(body);
        return resource;
    }

    private static async Task<TResource> ParseResourceAsync<TResource>(HttpRequest request, CancellationToken cancellationToken)
        where TResource : Resource
    {
        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidOperationException("Request body is required.");
        }

        var parser = new FhirJsonDeserializer();
        return parser.Deserialize<TResource>(body);
    }

    private static IResult FhirJson(Resource resource)
    {
        var json = SerializeFhir(resource);
        return Results.Text(json, "application/fhir+json");
    }

    private static string SerializeFhir(Resource resource)
    {
        var serializer = new FhirJsonSerializer();
        return serializer.SerializeToString(resource, true, null);
    }

    private static bool TypeMatches(string routeValue, string payloadType)
    {
        return string.Equals(routeValue, payloadType, StringComparison.OrdinalIgnoreCase);
    }
}
