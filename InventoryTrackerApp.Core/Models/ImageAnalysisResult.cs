using System.Text.Json.Serialization;

namespace InventoryTrackerApp.Core.Models
{
    public class ImageAnalysisResult
    {
        [JsonPropertyName("modelVersion")]
        public string ModelVersion { get; set; }

        [JsonPropertyName("metadata")]
        public Metadata Metadata { get; set; }

        [JsonPropertyName("readResult")]
        public ReadResult ReadResult { get; set; }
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
        public List<Block> Blocks { get; set; }
    }

    public class Block
    {
        [JsonPropertyName("lines")]
        public List<Line> Lines { get; set; }
    }

    public class Line
    {
        [JsonPropertyName("text")]
        public string Text { get; set; }
    }
}
