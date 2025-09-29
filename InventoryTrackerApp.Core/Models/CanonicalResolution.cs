namespace InventoryTrackerApp.Core.Models;

public sealed class CanonicalResolution
{
    public required int CanonicalId { get; init; }
    public required string CanonicalName { get; init; }
    public string? Category { get; init; }
    public double Confidence { get; init; }
    public string Source { get; init; } = "cache";
}
