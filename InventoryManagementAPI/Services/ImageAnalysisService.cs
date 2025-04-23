using InventoryManagementAPI.Models;
using System.Net.Http.Headers;
using System.Text.Json;

namespace InventoryManagementAPI.Services
{
    public class ImageAnalysisService
    {
        private readonly string _endpoint;
        private readonly string _key;

        public ImageAnalysisService(IConfiguration config)
        {
            _endpoint = config["AI_FOUNDRY_ENDPOINT"] ?? throw new InvalidOperationException("AI_FOUNDRY_ENDPOINT is not set.");
            _key = config["API_KEY"] ?? throw new InvalidOperationException("VISION_API_KEY environment variable is not set.");

            if (string.IsNullOrWhiteSpace(_endpoint) || string.IsNullOrWhiteSpace(_key))
                throw new InvalidOperationException("Missing Config.");
        }

        public async Task<string> AnalyzeImageAsync(Stream stream)
        {
            string url = $"{_endpoint}computervision/imageanalysis:analyze?features=read&gender-neutral-caption=false&api-version=2023-10-01";

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("Ocp-Apim-Subscription-Key", _key);

            //using var stream = File.OpenRead(imagePath);
            httpRequest.Content = new StreamContent(stream);
            httpRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");

            using var httpClient = new HttpClient();
            var httpResponse = await httpClient.SendAsync(httpRequest).ConfigureAwait(false);
            var responseContent = await httpResponse.Content.ReadAsStringAsync().ConfigureAwait(false);

            var deserializedObject = JsonSerializer.Deserialize<ImageAnalysisResult>(responseContent);

            string imgResultText = string.Join(Environment.NewLine,
                deserializedObject.ReadResult.Blocks.SelectMany(b => b.Lines).Select(l => l.Text));

            return imgResultText;
        }
    }
}
