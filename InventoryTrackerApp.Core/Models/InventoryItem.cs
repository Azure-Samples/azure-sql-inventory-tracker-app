namespace InventoryTrackerApp.Core.Models
{
    public class InventoryItem
    {
        public int Id { get; set; }
        public required string ProductName { get; set; }
        public DateTime DateAdded { get; set; }
        public string? Category { get; set; }
        public DateTime? ExpirationDate { get; set; }
    }
}
