namespace Somewhat.FhirHandler;

public sealed class FhirBundleDispatchSummary
{
    public int TotalEntries { get; set; }

    public int ProcessedEntries { get; set; }

    public int SkippedEntries { get; set; }

    public IReadOnlyCollection<string> UnhandledResourceTypes { get; set; } = Array.Empty<string>();
}
