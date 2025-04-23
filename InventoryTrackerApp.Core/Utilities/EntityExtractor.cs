using InventoryManagementAPI.Models;

namespace InventoryTrackerApp.Core.Utilities
{
    public static class EntityExtractor
    {
        private static readonly string ApiKey = Environment.GetEnvironmentVariable("TEXT_API_KEY") 
            ?? throw new InvalidOperationException("TEXT_API_KEY environment variable is not set.");

        public static List<InventoryItem> ExtractProductAndDate(List<TextEntity> entityResults)
        {
            var products = entityResults.Where(e => e.Entity == "Product").ToList();
            var dates = entityResults.Where(e => e.Entity == "DateTime").ToList();

            var inventoryItems = new List<InventoryItem>();

            DateTime? ExtractValidDate()
            {
                foreach (var date in dates)
                {
                    if (DateTime.TryParse(date.Text, out DateTime parsedDate) &&
                        parsedDate.Year > 1 && parsedDate.Month > 0 && parsedDate.Day > 0)
                    {
                        return parsedDate;
                    }
                }
                return null;
            }

            var validDate = ExtractValidDate();

            foreach (var product in products)
            {
                inventoryItems.Add(new InventoryItem
                {
                    ProductName = product.Text,
                    ExpirationDate = validDate,
                    DateAdded = DateTime.UtcNow,
                    // Use ApiKey if needed in processing
                });
            }

           return inventoryItems;
        }
    }
}
