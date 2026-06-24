using Somewhat.FhirHandler;
using Hl7.Fhir.Model;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddFhirHandler<InMemoryFhirResourceStore>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.MapGet("/", () => Results.Ok(new
{
	message = "FHIR sample: Organization is non-patient-centric, Immunization is patient-centric.",
	docs = "/swagger"
}));

app.MapFhirCrudEndpoints<Organization>(options =>
{
	options.RoutePrefix = "/v1/fhir";
	options.MapPatientCentricRoutes = false;
	options.MapNonPatientCentricRoutes = true;
});

app.MapFhirCrudEndpoints<Immunization>(options =>
{
	options.RoutePrefix = "/v1/fhir";
	options.MapPatientCentricRoutes = true;
	options.MapNonPatientCentricRoutes = false;
});

app.MapFhirBundle("bundle", cfg =>
{
	cfg.RoutePrefix = "/v1/fhir/bundle";
	cfg.AddResource<Organization>((item, _, _) =>
	{
		Console.WriteLine($"Organization received from bundle: {item.Id ?? "(no-id)"} - {item.Name}");
		return System.Threading.Tasks.Task.CompletedTask;
	});
	cfg.AddResource<Patient>((item, _, _) =>
	{
		Console.WriteLine($"Patient received from bundle: {item.Id ?? "(no-id)"} - {item.Name}");
		return System.Threading.Tasks.Task.CompletedTask;
	});
});
app.Run();
