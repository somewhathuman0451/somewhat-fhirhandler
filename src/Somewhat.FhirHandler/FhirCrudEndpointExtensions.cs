using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Task = System.Threading.Tasks.Task;

namespace Somewhat.FhirHandler;

public static class FhirCrudEndpointExtensions
{
    public static IEndpointRouteBuilder MapFhirBundle(
        this IEndpointRouteBuilder endpoints,
        Action<FhirBundleOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var options = new FhirBundleOptions();
        configure(options);

        var route = options.Route.TrimEnd('/');

        endpoints.MapPost(route, async Task<Results<Ok<FhirBundleDispatchSummary>, BadRequest<ProblemDetails>>> (HttpRequest request, CancellationToken cancellationToken) =>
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
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        return endpoints;
    }

    public static IEndpointRouteBuilder MapFhirCrudEndpoints(
        this IEndpointRouteBuilder endpoints,
        Action<FhirCrudApiOptions>? configure = null)
    {
        var options = new FhirCrudApiOptions();
        configure?.Invoke(options);

        var group = endpoints.MapGroup(options.RoutePrefix.TrimEnd('/'));

        group.MapGet("/{resourceType}", async (string resourceType, IFhirResourceStore store, CancellationToken cancellationToken) =>
        {
            var resources = await store.ListAsync(resourceType, cancellationToken);
            return Results.Json(resources);
        });

        group.MapGet("/{resourceType}/{id}", async (string resourceType, string id, IFhirResourceStore store, CancellationToken cancellationToken) =>
        {
            var resource = await store.GetAsync(resourceType, id, cancellationToken);
            return resource is null ? Results.NotFound() : FhirJson(resource);
        });

        group.MapPost("/{resourceType}", async (string resourceType, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
        {
            var resource = await ParseResourceAsync(request, cancellationToken);
            if (!TypeMatches(resourceType, resource.TypeName))
            {
                return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
            }

            var created = await store.CreateAsync(resource, cancellationToken);
            return Results.Created($"{options.RoutePrefix.TrimEnd('/')}/{resourceType}/{created.Id}", SerializeFhir(created));
        });

        group.MapPut("/{resourceType}/{id}", async (string resourceType, string id, HttpRequest request, IFhirResourceStore store, CancellationToken cancellationToken) =>
        {
            var resource = await ParseResourceAsync(request, cancellationToken);
            if (!TypeMatches(resourceType, resource.TypeName))
            {
                return Results.BadRequest(new { error = "Route resourceType does not match payload resourceType." });
            }

            var updated = await store.UpdateAsync(resourceType, id, resource, cancellationToken);
            return FhirJson(updated);
        });

        group.MapDelete("/{resourceType}/{id}", async (string resourceType, string id, IFhirResourceStore store, CancellationToken cancellationToken) =>
        {
            var deleted = await store.DeleteAsync(resourceType, id, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        return endpoints;
    }

    public static IEndpointRouteBuilder MapFhirCrudEndpoints<TResource>(
        this IEndpointRouteBuilder endpoints,
        Action<FhirCrudApiOptions>? configure = null)
        where TResource : Resource
    {
        var options = new FhirCrudApiOptions();
        configure?.Invoke(options);

        var routePrefix = options.RoutePrefix.TrimEnd('/');
        var resourceTypeName = ModelInfo.GetFhirTypeNameForType(typeof(TResource)) ?? typeof(TResource).Name;
        var resourceRoute = $"{routePrefix}/{resourceTypeName}";

        var group = endpoints.MapGroup(resourceRoute).WithTags(resourceTypeName);

        group.MapGet("/", async (IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
            {
                var resources = await store.ListAsync(cancellationToken);
                return TypedResults.Ok(resources);
            })
            .WithName($"List{resourceTypeName}")
            .Produces<IReadOnlyCollection<TResource>>(StatusCodes.Status200OK, "application/json");

        group.MapGet("/{id}", async Task<Results<Ok<TResource>, NotFound>> (string id, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
            {
                var resource = await store.GetAsync(id, cancellationToken);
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
                return TypedResults.Created($"{resourceRoute}/{created.Id}", created);
            })
            .WithName($"Create{resourceTypeName}")
            .Accepts<TResource>("application/fhir+json")
            .Produces<TResource>(StatusCodes.Status201Created, "application/json")
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapPut("/{id}", async Task<Results<Ok<TResource>, BadRequest<ProblemDetails>>> (string id, HttpRequest request, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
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

                var updated = await store.UpdateAsync(id, resource, cancellationToken);
                return TypedResults.Ok(updated);
            })
            .WithName($"Update{resourceTypeName}")
            .Accepts<TResource>("application/fhir+json")
            .Produces<TResource>(StatusCodes.Status200OK, "application/json")
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapDelete("/{id}", async Task<Results<NoContent, NotFound>> (string id, IFhirTypedResourceStore<TResource> store, CancellationToken cancellationToken) =>
            {
                var deleted = await store.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .WithName($"Delete{resourceTypeName}")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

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
