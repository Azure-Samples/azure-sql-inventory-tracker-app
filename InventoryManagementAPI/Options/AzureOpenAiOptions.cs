namespace InventoryManagementAPI.Options;

public sealed class AzureOpenAiOptions
{
    public const string SectionName = "AzureOpenAI";

    public string? Endpoint { get; set; }
    public string? Deployment { get; set; }
    public string? ApiKey { get; set; }
    public float Temperature { get; set; } = 0.1f;
    public int MaxOutputTokens { get; set; } = 256;
    public int CatalogSampleSize { get; set; } = 50;
    public double MinimumConfidence { get; set; } = 0.6d;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(Deployment);
}
