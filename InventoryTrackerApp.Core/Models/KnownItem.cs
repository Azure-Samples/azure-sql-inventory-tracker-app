namespace InventoryTrackerApp.Core.Models;

public sealed class KnownItem
{
    public int Id { get; init; }
    public required string CanonicalName { get; init; }
    public string? Category { get; init; }
}
