namespace InventoryTrackerApp.Core.Models;

public sealed class ProductCandidate
{
    public required string RawText { get; init; }
    public required string NormalizedRaw { get; init; }
    public required string ProductCore { get; init; }
    public DateTime? ExpiresOn { get; init; }
    public double Confidence { get; init; }
}
