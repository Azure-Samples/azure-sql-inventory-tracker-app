using System.Linq;
using InventoryManagementAPI.Services;
using Azure;
using Azure.AI.OpenAI;
using InventoryManagementAPI.Options;
using InventoryTrackerApp.Core.Models;
using InventoryTrackerApp.Core.Services;
using InventoryTrackerApp.Core.Utilities;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<InventoryService>();
builder.Services.AddSingleton<ImageAnalysisService>();
builder.Services.AddSingleton<TextAnalysisService>();
builder.Services.Configure<AzureOpenAiOptions>(builder.Configuration.GetSection(AzureOpenAiOptions.SectionName));

var azureOpenAiSnapshot = builder.Configuration.GetSection(AzureOpenAiOptions.SectionName).Get<AzureOpenAiOptions>();

if (azureOpenAiSnapshot?.IsConfigured is true)
{
    builder.Services.AddSingleton(provider =>
    {
        var options = provider.GetRequiredService<IOptions<AzureOpenAiOptions>>().Value;

        if (string.IsNullOrWhiteSpace(options.Endpoint))
        {
            throw new InvalidOperationException("Azure OpenAI endpoint is not configured.");
        }

        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new InvalidOperationException("Azure OpenAI API key is not configured.");
        }

        return new AzureOpenAIClient(new Uri(options.Endpoint), new AzureKeyCredential(options.ApiKey));
    });

    builder.Services.AddSingleton<ITextOnlyLlmResolver, AzureOpenAiTextOnlyLlmResolver>();
}
else
{
    builder.Services.AddSingleton<ITextOnlyLlmResolver, NoOpTextOnlyLlmResolver>();
}
var app = builder.Build();

app.MapGet("/", () => "This is the Inventory API");
app.MapGet("/items", async (InventoryService service) => await service.GetInventoryItemsAsync());

app.MapPost("/analyze",
    async (HttpRequest request,
           ImageAnalysisService imageAnalysisService,
           TextAnalysisService textAnalysisService,
           InventoryService inventoryService,
           ITextOnlyLlmResolver textOnlyLlmResolver,
           ILogger<Program> logger) =>
{
    logger.LogInformation("Received /analyze request with length {Length}", request.ContentLength);

    if (!request.HasFormContentType)
    {
        logger.LogWarning("Rejecting analyze request: bad content type {ContentType}", request.ContentType);
        return Results.BadRequest("Invalid content type.");
    }

    var form = await request.ReadFormAsync();
    var file = form.Files["file"];

    if (file == null || file.Length == 0)
    {
        logger.LogWarning("Rejecting analyze request: no file uploaded.");
        return Results.BadRequest("No file uploaded.");
    }

    try
    {
        await using var stream = file.OpenReadStream();
        ImageAnalysisResult analysisResult = await imageAnalysisService.AnalyzeImageAsync(stream);
        var extractedText = ImageAnalysisService.ExtractText(analysisResult);
        var analyzedText = textAnalysisService.RecognizeEntities(extractedText);
        var truncatedText = extractedText.Length > 2000 ? extractedText[..2000] + "…" : extractedText;
        var candidates = EntityExtractor.ExtractProductCandidates(analyzedText);
        logger.LogInformation("Extracted product candidates: {Count}", candidates.Count);
        foreach (var candidate in candidates)
        {
            logger.LogInformation("Candidate: RawText={RawText}, NormalizedRaw={NormalizedRaw}, ProductCore={ProductCore}, ExpiresOn={ExpiresOn}, Confidence={Confidence}",
            candidate.RawText, candidate.NormalizedRaw, candidate.ProductCore, candidate.ExpiresOn, candidate.Confidence);
        }
        if (candidates.Count == 0)
        {
            logger.LogInformation("No product candidates detected in OCR results.");
            return Results.Ok(new
            {
                matched = false,
                candidates = Array.Empty<object>()
            });
        }

    var orderedCandidates = candidates.ToList();

    CanonicalResolution? acceptedResolution = null;
    ProductCandidate? acceptedCandidate = null;
    var isSingleCandidate = orderedCandidates.Count == 1;
    var acceptedFromCandidate = false;
    var acceptedFromLexicon = false;
    FridgeLexiconMatch? acceptedLexiconMatch = null;

        foreach (var candidate in orderedCandidates)
        {
            logger.LogInformation("Resolving product candidate {NormalizedRaw} (core: {ProductCore}).", candidate.NormalizedRaw, candidate.ProductCore);

            var synonymResolution = await inventoryService.ResolveSynonymAsync(candidate.NormalizedRaw);
            if (synonymResolution != null)
            {
                acceptedResolution = synonymResolution;
                acceptedCandidate = candidate;
                break;
            }

            var lexiconMatch = await inventoryService.ResolveFridgeLexiconMatchAsync(candidate.ProductCore);
            if (lexiconMatch != null &&
                lexiconMatch.Similarity >= 80 &&
                lexiconMatch.MatchType.Equals("match", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogInformation(
                    "Accepted lexicon match {Item} (similarity {Similarity}%) for product core {ProductCore}.",
                    lexiconMatch.Item,
                    lexiconMatch.Similarity,
                    candidate.ProductCore);

                acceptedCandidate = candidate;
                acceptedFromLexicon = true;
                acceptedLexiconMatch = lexiconMatch;
                break;
            }

            var catalogResolution = await inventoryService.ResolveCatalogAsync(candidate.ProductCore);
            if (catalogResolution != null && catalogResolution.Confidence >= 0.80)
            {
                await inventoryService.UpsertSynonymAsync(candidate.NormalizedRaw, catalogResolution.CanonicalId, "rule", catalogResolution.Confidence);
                acceptedResolution = catalogResolution;
                acceptedCandidate = candidate;
                break;
            }
        }

        if (acceptedCandidate == null)
        {
            if (isSingleCandidate)
            {
                logger.LogInformation(
                    "Accepting single product candidate {ProductCore} without OCR confidence weighting.",
                    orderedCandidates[0].ProductCore);

                acceptedCandidate = orderedCandidates[0];
                acceptedFromCandidate = true;
            }
            else
            {
                logger.LogInformation("No deterministic resolution found; evaluating candidates with LLM as last resort.");
                foreach (var candidate in orderedCandidates)
                {
                    var llmResolution = await textOnlyLlmResolver.ResolveAsync(candidate);
                    if (llmResolution != null)
                    {
                        await inventoryService.UpsertSynonymAsync(candidate.NormalizedRaw, llmResolution.CanonicalId, "llm", llmResolution.Confidence);
                        acceptedResolution = llmResolution;
                        acceptedCandidate = candidate;
                        break;
                    }
                }
            }
        }

        if (acceptedCandidate != null)
        {
            var resolvedName = acceptedResolution?.CanonicalName
                ?? (acceptedFromLexicon ? acceptedLexiconMatch?.Item ?? acceptedCandidate.ProductCore : acceptedCandidate.ProductCore);
            var resolvedCategory = acceptedResolution?.Category
                ?? (acceptedFromLexicon ? acceptedLexiconMatch?.Category : null);
            double? resolvedConfidence = acceptedResolution?.Confidence;
            if (acceptedFromLexicon)
            {
                resolvedConfidence = Math.Clamp((acceptedLexiconMatch?.Similarity ?? 0) / 100d, 0d, 1d);
            }
            else if (acceptedFromCandidate)
            {
                resolvedConfidence = null;
            }
            var resolvedSource = acceptedResolution?.Source
                ?? (acceptedFromLexicon ? "lexicon-match" : acceptedFromCandidate ? "candidate" : "unknown");
            int? resolvedCanonicalId = acceptedResolution?.CanonicalId;

            var persistedItem = new InventoryItem
            {
                ProductName = resolvedName,
                Category = resolvedCategory,
                ExpirationDate = acceptedCandidate.ExpiresOn,
                DateAdded = DateTime.UtcNow
            };

            await inventoryService.AddInventoryItemAsync(persistedItem);

            logger.LogInformation("Resolved {RawText} to {ResolvedName} via {Source}.", acceptedCandidate.RawText, resolvedName, resolvedSource);

            return Results.Ok(new
            {
                matched = true,
                resolution = new
                {
                    Source = resolvedSource,
                    Confidence = resolvedConfidence
                },
                canonical = new
                {
                    CanonicalId = resolvedCanonicalId,
                    CanonicalName = resolvedName,
                    Category = resolvedCategory
                },
                item = new
                {
                    productName = persistedItem.ProductName,
                    category = persistedItem.Category,
                    expirationDate = persistedItem.ExpirationDate,
                    persistedItem.DateAdded
                },
                raw = new
                {
                    acceptedCandidate.RawText,
                    acceptedCandidate.NormalizedRaw,
                    acceptedCandidate.ProductCore,
                    acceptedCandidate.ExpiresOn
                }
            });
        }

        logger.LogInformation("Unable to resolve any canonical items for {Count} candidates; returning unresolved list.", candidates.Count);

        return Results.Ok(new
        {
            matched = false,
            candidates = orderedCandidates.Select(candidate => new
            {
                candidate.RawText,
                candidate.NormalizedRaw,
                candidate.ProductCore,
                candidate.ExpiresOn
            })
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error analyzing uploaded image.");
        return Results.Problem($"Error analyzing image: {ex.Message}", statusCode: 500);
    }
});

app.Run();