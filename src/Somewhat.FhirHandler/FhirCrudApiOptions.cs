namespace Somewhat.FhirHandler;

public sealed class FhirCrudApiOptions
{
    public string RoutePrefix { get; set; } = "/fhir";

    public bool MapPatientCentricRoutes { get; set; } = true;

    public bool MapNonPatientCentricRoutes { get; set; } = true;

    [Obsolete("Use MapNonPatientCentricRoutes instead.")]
    public bool MapLegacyRoutes
    {
        get => MapNonPatientCentricRoutes;
        set => MapNonPatientCentricRoutes = value;
    }
}
