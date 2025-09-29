using System;
using System.Linq;
using Azure;
using Azure.AI.TextAnalytics;
using Microsoft.Extensions.Configuration;
using InventoryTrackerApp.Core.Models;
using InventoryTrackerApp.Core.Utilities;

namespace InventoryTrackerApp.Core.Services
{
    public class TextAnalysisService
    {
        private static readonly string[] AllowedCategories =
        {
            EntityCategory.Product.ToString(),
            EntityCategory.DateTime.ToString()
        };

        private readonly TextAnalyticsClient _client;

        public TextAnalysisService(IConfiguration config)
        {
            var endpoint = config["AI_FOUNDRY_ENDPOINT"];
            var key = config["API_KEY"];

            if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("Missing Config.");

            _client = new TextAnalyticsClient(new Uri(endpoint), new AzureKeyCredential(key));
        }

        public List<TextEntity> RecognizeEntities(string input)
        {
            var result = new List<TextEntity>();
            var response = _client.RecognizeEntities(input, "en");

            foreach (var entity in response.Value)
            {
                if (!AllowedCategories.Contains(entity.Category.ToString(), StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                string normalizedText = entity.Text;
                DateTime? normalizedExpiration = null;
                string? normalizedRaw = null;
                string? productCore = null;

                if (entity.Category == EntityCategory.Product)
                {
                    var normalization = ProductCoreNormalizer.Normalize(entity.Text);

                    if (!string.IsNullOrWhiteSpace(normalization.ProductCore))
                    {
                        normalizedText = normalization.ProductCore;
                        productCore = normalization.ProductCore;
                    }

                    normalizedRaw = string.IsNullOrWhiteSpace(normalization.NormalizedRaw)
                        ? normalization.ProductCore
                        : normalization.NormalizedRaw;
                    normalizedExpiration = normalization.ExpiresOn;
                }

                result.Add(new TextEntity
                {
                    Text = normalizedText,
                    Entity = entity.Category.ToString(),
                    ConfidenceScore = entity.ConfidenceScore,
                    OriginalText = entity.Text,
                    NormalizedRaw = normalizedRaw,
                    ProductCore = productCore,
                    ExpiresOn = normalizedExpiration
                });

                if (normalizedExpiration is DateTime expiration &&
                    !result.Any(e =>
                        e.Entity.Equals("DateTime", StringComparison.OrdinalIgnoreCase) &&
                        DateTime.TryParse(e.Text, out var existing) &&
                        existing.Date == expiration.Date))
                {
                    result.Add(new TextEntity
                    {
                        Text = expiration.ToString("yyyy-MM-dd"),
                        Entity = "DateTime",
                        ConfidenceScore = entity.ConfidenceScore,
                        ExpiresOn = expiration
                    });
                }
            }

            return result;
        }
    }
}