using System;
using System.Linq;
using InventoryTrackerApp.Core.Models;

namespace InventoryTrackerApp.Core.Utilities
{
    public static class EntityExtractor
    {
        private static readonly string[] ProductEntityLabels = { "Product", "CommercialItem" };

        public static List<ProductCandidate> ExtractProductCandidates(List<TextEntity> entityResults)
        {
            var products = entityResults
                .Where(e => ProductEntityLabels.Contains(e.Entity, StringComparer.OrdinalIgnoreCase))
                .ToList();

            var dates = entityResults
                .Where(e => e.Entity.Equals("DateTime", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var candidates = new List<ProductCandidate>();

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
                var productCore = string.IsNullOrWhiteSpace(product.ProductCore)
                    ? (string.IsNullOrWhiteSpace(product.NormalizedRaw) ? product.Text : product.NormalizedRaw)
                    : product.ProductCore;

                if (string.IsNullOrWhiteSpace(productCore))
                {
                    productCore = product.OriginalText ?? product.Text;
                }

                if (string.IsNullOrWhiteSpace(productCore))
                {
                    continue;
                }

                var normalizedRaw = product.NormalizedRaw;
                if (string.IsNullOrWhiteSpace(normalizedRaw))
                {
                    normalizedRaw = productCore;
                }

                candidates.Add(new ProductCandidate
                {
                    RawText = product.OriginalText ?? product.Text,
                    NormalizedRaw = normalizedRaw,
                    ProductCore = productCore,
                    ExpiresOn = product.ExpiresOn ?? validDate,
                    Confidence = product.ConfidenceScore
                });
            }

            return candidates;
        }
    }
}