# Somewhat.FhirHandler

`Somewhat.FhirHandler` is a .NET library that wraps FHIR resources and exposes them as CRUD APIs through ASP.NET Core Minimal APIs.

## Features

- Generic CRUD route mapping for FHIR resources.
- Interface-based storage abstraction (`IFhirResourceStore`) so you can plug in your own backend.
- Built-in in-memory implementation for local development and tests.
- FHIR JSON serialization using `Hl7.Fhir.R4`.

## Install

From the library folder:

```bash
dotnet add package Hl7.Fhir.R4
```

Or reference this project directly from your API host.

## Quick Start

### Option 1: Dynamic Resource Type Route

In your API project:

```csharp
using Somewhat.FhirHandler;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFhirHandler<InMemoryFhirResourceStore>();
// Or use a custom store:
// builder.Services.AddSomewhatFhirHandler<MyCustomFhirStore>();

var app = builder.Build();

app.MapFhirCrudEndpoints(options =>
{
    options.RoutePrefix = "/fhir";
});

app.Run();
```

### Option 2: Strongly Typed Single Resource Route (Recommended)

Use generics to expose CRUD endpoints for one specific FHIR resource type and get typed Swagger schemas.

```csharp
using Somewhat.FhirHandler;
using Hl7.Fhir.Model;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFhirHandler<InMemoryFhirResourceStore>();

var app = builder.Build();

app.MapFhirCrudEndpoints<Organization>(options =>
{
  options.RoutePrefix = "/fhir";
});

app.Run();
```

This exposes only:

- `GET /fhir/Organization`
- `GET /fhir/Organization/{id}`
- `POST /fhir/Organization`
- `PUT /fhir/Organization/{id}`
- `DELETE /fhir/Organization/{id}`

### Option 3: Bundle Dispatching by Entry Resource Type

Accept a `Bundle` as `POST` and route each entry to typed handlers.

```csharp
using Somewhat.FhirHandler;
using Hl7.Fhir.Model;

app.MapFhirBundle(cfg =>
{
  cfg.Route = "/fhir/bundle";

  cfg.AddResource<Organization>(item =>
  {
    // what to do with each Organization resource from the bundle
  });
});
```

This endpoint accepts:

- `POST /fhir/bundle`

and returns a dispatch summary (`total`, `processed`, `skipped`, and unhandled resource types).

## Exposed Endpoints

- `GET /fhir/{resourceType}`: List resources by type.
- `GET /fhir/{resourceType}/{id}`: Get one resource by type/id.
- `POST /fhir/{resourceType}`: Create resource.
- `PUT /fhir/{resourceType}/{id}`: Upsert resource.
- `DELETE /fhir/{resourceType}/{id}`: Delete resource.

## Example Request

```http
POST /fhir/Patient
Content-Type: application/fhir+json

{
  "resourceType": "Patient",
  "name": [
    {
      "family": "Doe",
      "given": ["Jane"]
    }
  ]
}
```

## Notes

- Route `resourceType` must match payload `resourceType` for create/update requests.
- Generic route mapping (`MapFhirCrudEndpoints<TResource>`) binds to the exact FHIR type from `TResource`.
- Bundle mapping (`MapFhirBundle`) dispatches bundle entry resources to handlers registered via `AddResource<TResource>(...)`.
- The in-memory store is not persistent and is intended for development/testing.
- For production, implement `IFhirResourceStore` backed by your FHIR server or datastore.
