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
    options.MapPatientCentricRoutes = true;
    options.MapNonPatientCentricRoutes = true;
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
    options.MapPatientCentricRoutes = false;
    options.MapNonPatientCentricRoutes = true;
});

app.MapFhirCrudEndpoints<Immunization>(options =>
{
    options.RoutePrefix = "/fhir";
    options.MapPatientCentricRoutes = true;
    options.MapNonPatientCentricRoutes = false;
});

app.Run();
```

This exposes only:

- `GET /fhir/Organization`
- `GET /fhir/Organization/{resourceId}`
- `POST /fhir/Organization`
- `PUT /fhir/Organization/{resourceId}`
- `DELETE /fhir/Organization/{resourceId}`
- `GET /fhir/patient/{patientId}/Immunization`
- `GET /fhir/patient/{patientId}/Immunization/{resourceId}`
- `POST /fhir/patient/{patientId}/Immunization`
- `PUT /fhir/patient/{patientId}/Immunization/{resourceId}`
- `DELETE /fhir/patient/{patientId}/Immunization/{resourceId}`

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

- `GET /fhir/patient/{patientId}/{resourceTypeName}`: List resources for a patient by type.
- `GET /fhir/patient/{patientId}/{resourceTypeName}/{resourceId}`: Get one patient resource by type/id.
- `POST /fhir/patient/{patientId}/{resourceTypeName}`: Create resource for a patient.
- `PUT /fhir/patient/{patientId}/{resourceTypeName}/{resourceId}`: Upsert patient resource.
- `DELETE /fhir/patient/{patientId}/{resourceTypeName}/{resourceId}`: Delete patient resource.
- `GET /fhir/{resourceTypeName}`: List non-patient-centric resources by type.
- `GET /fhir/{resourceTypeName}/{resourceId}`: Get one non-patient-centric resource by type/id.
- `POST /fhir/{resourceTypeName}`: Create non-patient-centric resource.
- `PUT /fhir/{resourceTypeName}/{resourceId}`: Upsert non-patient-centric resource.
- `DELETE /fhir/{resourceTypeName}/{resourceId}`: Delete non-patient-centric resource.

## Example Request

```http
POST /fhir/patient/patient-123/Patient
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

- Route `resourceTypeName` must match payload `resourceType` for create/update requests.
- Generic route mapping (`MapFhirCrudEndpoints<TResource>`) binds to the exact FHIR type from `TResource`.
- Use `FhirCrudApiOptions.MapPatientCentricRoutes` and `FhirCrudApiOptions.MapNonPatientCentricRoutes` to enable either or both route sets.
- `IFhirResourceStore` receives `patientId` on each CRUD operation so backends can partition data by patient/container.
- Bundle mapping (`MapFhirBundle`) dispatches bundle entry resources to handlers registered via `AddResource<TResource>(...)`.
- The in-memory store is not persistent and is intended for development/testing.
- For production, implement `IFhirResourceStore` backed by your FHIR server or datastore.
