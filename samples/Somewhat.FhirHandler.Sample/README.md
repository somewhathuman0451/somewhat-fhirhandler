# Somewhat.FhirHandler Sample

This sample demonstrates how to use `Somewhat.FhirHandler` generics to expose `Organization` CRUD APIs and dispatch incoming `Bundle` resources in ASP.NET Core.

## Run

```bash
cd /workspaces/fhir-crud-wrapper/Somewhat.FhirHandler.Sample
dotnet run
```

Open:

- `http://localhost:5000/swagger` (or the HTTPS URL shown in logs)

## Endpoints

- `GET /fhir/Organization`
- `GET /fhir/Organization/{id}`
- `POST /fhir/Organization`
- `PUT /fhir/Organization/{id}`
- `DELETE /fhir/Organization/{id}`
- `POST /fhir/bundle` (dispatch entries by resource type)

## Example

```http
POST /fhir/Organization
Content-Type: application/fhir+json

{
  "resourceType": "Organization",
  "name": "Acme Health"
}
```

Then fetch the created resource:

```http
GET /fhir/Organization/{id}
```

Bundle dispatch example:

```http
POST /fhir/bundle
Content-Type: application/fhir+json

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
```

Bundle dispatch configuration style:

```csharp
app.MapFhirBundle(cfg =>
{
   cfg.AddResource<Organization>(item =>
   {
      // what to do when it receives this item
   });
});
```

The sample uses an in-memory store and does not persist data.
