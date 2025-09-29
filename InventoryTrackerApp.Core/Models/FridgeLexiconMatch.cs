namespace InventoryTrackerApp.Core.Models;

public sealed class FridgeLexiconMatch
{
    public required string Item { get; init; }
    public string? Category { get; init; }
    public int Similarity { get; init; }
    public string MatchType { get; init; } = "match";
}
