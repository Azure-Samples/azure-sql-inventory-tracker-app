using System;
using System.Linq;
using InventoryTrackerApp.Core.Models;

namespace InventoryTrackerApp.Core.Utilities
{
    public static class EntityExtractor
    {
        private static readonly string[] ProductEntityLabels = { "Product", "CommercialItem" };

        public static List<InventoryItem> ExtractProductAndDate(List<TextEntity> entityResults)
        {
            var products = entityResults
                .Where(e => ProductEntityLabels.Contains(e.Entity, StringComparer.OrdinalIgnoreCase))
                .ToList();

            var dates = entityResults
                .Where(e => e.Entity.Equals("DateTime", StringComparison.OrdinalIgnoreCase))
                .ToList();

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
                    DateAdded = DateTime.UtcNow
                });
            }

            return inventoryItems;
        }
    }
}