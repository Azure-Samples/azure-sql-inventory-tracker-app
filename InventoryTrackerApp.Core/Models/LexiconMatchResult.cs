namespace InventoryTrackerApp.Core.Models;

public enum LexiconMatchType
{
    Match,
    Suggestion
}

public sealed class LexiconSuggestion
{
    public required string ProductName { get; init; }
    public string? Category { get; init; }
    public int Similarity { get; init; }
}

public sealed class LexiconMatchResult
{
    public InventoryItem? MatchedItem { get; init; }
    public IReadOnlyList<LexiconSuggestion> Suggestions { get; init; } = Array.Empty<LexiconSuggestion>();
    public string? SourceProduct { get; init; }
}
