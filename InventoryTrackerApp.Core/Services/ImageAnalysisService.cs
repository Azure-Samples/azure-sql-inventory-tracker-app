using System.Text.Json;
using System.Net.Http.Headers;
using System.Linq;
using Microsoft.Extensions.Configuration;
using InventoryTrackerApp.Core.Models;

namespace InventoryTrackerApp.Core.Services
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

        public async Task<ImageAnalysisResult> AnalyzeImageAsync(Stream imageStream, CancellationToken cancellationToken = default)
        {
            string url = $"{_endpoint}computervision/imageanalysis:analyze?features=read&gender-neutral-caption=false&api-version=2023-10-01";

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("Ocp-Apim-Subscription-Key", _key);

            httpRequest.Content = new StreamContent(imageStream);
            httpRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");

            using var httpClient = new HttpClient();
            var httpResponse = await httpClient.SendAsync(httpRequest, cancellationToken).ConfigureAwait(false);
            httpResponse.EnsureSuccessStatusCode();

            await using var responseStream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var deserialized = await JsonSerializer.DeserializeAsync<ImageAnalysisResult>(responseStream, cancellationToken: cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Unable to deserialize image analysis response.");

            return deserialized;
        }

        public async Task<ImageAnalysisResult> AnalyzeImageAsync(string imagePath, CancellationToken cancellationToken = default)
        {
            await using var stream = File.OpenRead(imagePath);
            return await AnalyzeImageAsync(stream, cancellationToken).ConfigureAwait(false);
        }

        public static string ExtractText(ImageAnalysisResult analysisResult)
        {
            return string.Join(Environment.NewLine,
                analysisResult.ReadResult.Blocks
                    .SelectMany(block => block.Lines)
                    .Select(line => line.Text));
        }
    }
}
