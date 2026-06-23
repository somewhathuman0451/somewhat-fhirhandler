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
	message = "FHIR Organization CRUD + Bundle dispatcher sample is running.",
	docs = "/swagger",
	fhirResources = new[] { "/fhir/Organization", "/fhir/bundle" }
}));

app.MapFhirCrudEndpoints<Organization>(options =>
{
	options.RoutePrefix = "/fhir";
});

app.MapFhirBundle(cfg =>
{
	cfg.Route = "/fhir/bundle";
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
