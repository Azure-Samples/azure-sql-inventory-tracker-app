namespace InventoryTrackerApp.Core.Models
{
    public class TextEntity
    {
        public required string Text { get; set; }
        public required string Entity { get; set; }
        public double ConfidenceScore { get; set; }
        public string? OriginalText { get; set; }
        public string? NormalizedRaw { get; set; }
        public string? ProductCore { get; set; }
        public DateTime? ExpiresOn { get; set; }
    }
}
