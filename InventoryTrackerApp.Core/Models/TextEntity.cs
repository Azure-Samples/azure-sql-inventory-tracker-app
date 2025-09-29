namespace InventoryTrackerApp.Core.Models
{
    public class TextEntity
    {
        public required string Text { get; set; }
        public required string Entity { get; set; }
        public double ConfidenceScore { get; set; }
    }
}
