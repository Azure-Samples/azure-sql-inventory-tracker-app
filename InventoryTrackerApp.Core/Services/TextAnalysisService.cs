using Azure;
using Azure.AI.TextAnalytics;
using Microsoft.Extensions.Configuration;
using InventoryTrackerApp.Core.Models;

namespace InventoryTrackerApp.Core.Services
{
    public class TextAnalysisService
    {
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
                result.Add(new TextEntity
                {
                    Text = entity.Text,
                    Entity = entity.Category.ToString(),
                    ConfidenceScore = entity.ConfidenceScore
                });
            }

            return result;
        }
    }
}
