using System.Text.Json.Serialization;

namespace InventoryTrackerApp.Core.Models
{
    public class ImageAnalysisResult
    {
        [JsonPropertyName("modelVersion")]
    public required string ModelVersion { get; set; }

        [JsonPropertyName("metadata")]
    public required Metadata Metadata { get; set; }

        [JsonPropertyName("readResult")]
    public required ReadResult ReadResult { get; set; }
    }

    public class Metadata
    {
        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }
    }

    public class ReadResult
    {
        [JsonPropertyName("blocks")]
    public required List<Block> Blocks { get; set; }
    }

    public class Block
    {
        [JsonPropertyName("lines")]
    public required List<Line> Lines { get; set; }
    }

    public class Line
    {
        [JsonPropertyName("text")]
    public required string Text { get; set; }
    }
}
