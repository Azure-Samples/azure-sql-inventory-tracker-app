using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.AI.OpenAI;
using InventoryManagementAPI.Options;
using InventoryTrackerApp.Core.Models;
using InventoryTrackerApp.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace InventoryManagementAPI.Services;

public interface ITextOnlyLlmResolver
{
    Task<CanonicalResolution?> ResolveAsync(ProductCandidate candidate, CancellationToken cancellationToken = default);
}

internal sealed class AzureOpenAiTextOnlyLlmResolver : ITextOnlyLlmResolver
{
    private readonly ChatClient _chatClient;
    private readonly AzureOpenAiOptions _options;
    private readonly InventoryService _inventoryService;
    private readonly ILogger<AzureOpenAiTextOnlyLlmResolver> _logger;

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    public AzureOpenAiTextOnlyLlmResolver(
        AzureOpenAIClient client,
        IOptions<AzureOpenAiOptions> options,
        InventoryService inventoryService,
        ILogger<AzureOpenAiTextOnlyLlmResolver> logger)
    {
        _options = options.Value ?? throw new ArgumentNullException(nameof(options));
        _inventoryService = inventoryService;
        _logger = logger;
        _chatClient = client.GetChatClient(_options.Deployment!);
    }

    public async Task<CanonicalResolution?> ResolveAsync(ProductCandidate candidate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        var catalog = await _inventoryService
            .GetKnownItemsAsync(_options.CatalogSampleSize, cancellationToken)
            .ConfigureAwait(false);

        if (catalog.Count == 0)
        {
            _logger.LogWarning("KnownItems catalog is empty; skipping LLM resolution for {ProductCore}.", candidate.ProductCore);
            return null;
        }

        var systemPrompt = "You are an expert grocery catalog resolver. Always choose the best matching canonical item ID from the provided list or return null if none apply.";
        var userPrompt = BuildUserPrompt(candidate, catalog);

        var chatMessages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt),
            new UserChatMessage(userPrompt)
        };

        var chatOptions = new ChatCompletionOptions
        {
            Temperature = _options.Temperature,
            MaxOutputTokenCount = _options.MaxOutputTokens,
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        try
        {
            var response = await _chatClient
                .CompleteChatAsync(chatMessages, chatOptions, cancellationToken)
                .ConfigureAwait(false);

            if (response.Value.Content.Count == 0)
            {
                _logger.LogWarning("LLM response contained no choices for {ProductCore}.", candidate.ProductCore);
                return null;
            }

            var content = ExtractTextContent(response.Value);

            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("LLM returned empty content for {ProductCore}.", candidate.ProductCore);
                return null;
            }

            var (canonicalId, canonicalName, confidence) = ParseStructuredResponse(content);
            if (canonicalId is null && string.IsNullOrWhiteSpace(canonicalName))
            {
                _logger.LogInformation("LLM could not resolve a canonical item for {ProductCore}.", candidate.ProductCore);
                return null;
            }

            var resolved = FindCatalogEntry(catalog, canonicalId, canonicalName);
            if (resolved is null)
            {
                _logger.LogWarning(
                    "LLM returned canonicalId '{CanonicalId}' / canonicalName '{CanonicalName}' but it was not found in the catalog.",
                    canonicalId,
                    canonicalName);
                return null;
            }

            var normalizedConfidence = Math.Clamp(confidence ?? 0.7d, 0d, 1d);
            if (normalizedConfidence < _options.MinimumConfidence)
            {
                _logger.LogInformation(
                    "LLM resolution confidence {Confidence:P1} below threshold {Threshold:P1} for {ProductCore}.",
                    normalizedConfidence,
                    _options.MinimumConfidence,
                    candidate.ProductCore);
                return null;
            }

            return new CanonicalResolution
            {
                CanonicalId = resolved.Id,
                CanonicalName = resolved.CanonicalName,
                Category = resolved.Category,
                Confidence = normalizedConfidence,
                Source = "llm"
            };
        }
        catch (RequestFailedException ex)
        {
            _logger.LogError(ex, "Azure OpenAI request failed for {ProductCore}.", candidate.ProductCore);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while running Azure OpenAI resolver for {ProductCore}.", candidate.ProductCore);
        }

        return null;
    }

    private static string BuildUserPrompt(ProductCandidate candidate, IReadOnlyList<KnownItem> catalog)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You must choose exactly one canonical item ID from the catalog list below or respond with null if nothing matches.");
        builder.AppendLine("Respond with JSON using keys: canonicalId (number or null), canonicalName (string or null), confidence (0-1), reason (string).");
        builder.AppendLine();
        builder.AppendLine($"Extracted product (raw): {candidate.RawText}");
        builder.AppendLine($"Normalized raw: {candidate.NormalizedRaw}");
        builder.AppendLine($"Product core: {candidate.ProductCore}");
        builder.AppendLine($"Expires on: {(candidate.ExpiresOn?.ToString("yyyy-MM-dd") ?? "unknown")}" );
        builder.AppendLine();
        builder.AppendLine("Catalog (Id | Name | Category):");

        foreach (var item in catalog)
        {
            builder.AppendLine($"- {item.Id} | {item.CanonicalName} | {item.Category ?? "(none)"}");
        }

        return builder.ToString();
    }

    private static (int? CanonicalId, string? CanonicalName, double? Confidence) ParseStructuredResponse(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content, JsonOptions);
            var root = document.RootElement;

            int? canonicalId = null;
            if (root.TryGetProperty("canonicalId", out var idElement) && idElement.ValueKind is JsonValueKind.Number && idElement.TryGetInt32(out var idValue))
            {
                canonicalId = idValue;
            }

            string? canonicalName = null;
            if (root.TryGetProperty("canonicalName", out var nameElement) && nameElement.ValueKind is JsonValueKind.String)
            {
                canonicalName = nameElement.GetString();
            }

            double? confidence = null;
            if (root.TryGetProperty("confidence", out var confidenceElement) && confidenceElement.ValueKind is JsonValueKind.Number)
            {
                confidence = confidenceElement.GetDouble();
            }

            return (canonicalId, canonicalName, confidence);
        }
        catch (JsonException)
        {
            return (null, null, null);
        }
    }

    private static string ExtractTextContent(ChatCompletion completion)
    {
        if (completion.Content.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();

        foreach (var part in completion.Content)
        {
            if (part.Kind == ChatMessageContentPartKind.Text && !string.IsNullOrWhiteSpace(part.Text))
            {
                builder.Append(part.Text);
            }
        }

        return builder.ToString();
    }

    private static KnownItem? FindCatalogEntry(IReadOnlyList<KnownItem> catalog, int? canonicalId, string? canonicalName)
    {
        if (canonicalId.HasValue)
        {
            var byId = catalog.FirstOrDefault(item => item.Id == canonicalId.Value);
            if (byId is not null)
            {
                return byId;
            }
        }

        if (!string.IsNullOrWhiteSpace(canonicalName))
        {
            return catalog.FirstOrDefault(item => string.Equals(item.CanonicalName, canonicalName, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }
}

public sealed class NoOpTextOnlyLlmResolver : ITextOnlyLlmResolver
{
    private readonly ILogger<NoOpTextOnlyLlmResolver> _logger;

    public NoOpTextOnlyLlmResolver(ILogger<NoOpTextOnlyLlmResolver> logger)
    {
        _logger = logger;
    }

    public Task<CanonicalResolution?> ResolveAsync(ProductCandidate candidate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Invoking placeholder text-only LLM resolver for {ProductCore}.", candidate.ProductCore);
        return Task.FromResult<CanonicalResolution?>(null);
    }
}
