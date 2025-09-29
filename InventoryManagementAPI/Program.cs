using InventoryManagementAPI.Services;
using InventoryTrackerApp.Core.Models;
using InventoryTrackerApp.Core.Services;
using InventoryTrackerApp.Core.Utilities;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<InventoryService>();
builder.Services.AddSingleton<ImageAnalysisService>();
builder.Services.AddSingleton<TextAnalysisService>();
builder.Services.AddSingleton<ITextOnlyLlmResolver, NoOpTextOnlyLlmResolver>();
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
        var candidates = EntityExtractor.ExtractProductCandidates(analyzedText);

        if (candidates.Count == 0)
        {
            logger.LogInformation("No product candidates detected in OCR results.");
            return Results.Ok(new
            {
                matched = false,
                candidates = Array.Empty<object>()
            });
        }

    CanonicalResolution? acceptedResolution = null;
    ProductCandidate? acceptedCandidate = null;

        foreach (var candidate in candidates)
        {
            logger.LogInformation("Resolving product candidate {NormalizedRaw} (core: {ProductCore}).", candidate.NormalizedRaw, candidate.ProductCore);

            var synonymResolution = await inventoryService.ResolveSynonymAsync(candidate.NormalizedRaw);
            if (synonymResolution != null)
            {
                acceptedResolution = synonymResolution;
                acceptedCandidate = candidate;
                break;
            }

            var catalogResolution = await inventoryService.ResolveCatalogAsync(candidate.ProductCore);
            if (catalogResolution != null && catalogResolution.Confidence >= 0.60)
            {
                await inventoryService.UpsertSynonymAsync(candidate.NormalizedRaw, catalogResolution.CanonicalId, "rule", catalogResolution.Confidence);
                acceptedResolution = catalogResolution;
                acceptedCandidate = candidate;
                break;
            }

            var llmResolution = await textOnlyLlmResolver.ResolveAsync(candidate);
            if (llmResolution != null)
            {
                await inventoryService.UpsertSynonymAsync(candidate.NormalizedRaw, llmResolution.CanonicalId, "llm", llmResolution.Confidence);
                acceptedResolution = llmResolution;
                acceptedCandidate = candidate;
                break;
            }

        }

        if (acceptedResolution != null && acceptedCandidate != null)
        {
            var persistedItem = new InventoryItem
            {
                ProductName = acceptedResolution.CanonicalName,
                Category = acceptedResolution.Category,
                ExpirationDate = acceptedCandidate.ExpiresOn,
                DateAdded = DateTime.UtcNow
            };

            await inventoryService.AddInventoryItemAsync(persistedItem);

            logger.LogInformation("Resolved {RawText} to canonical {CanonicalName} via {Source}.", acceptedCandidate.RawText, acceptedResolution.CanonicalName, acceptedResolution.Source);

            return Results.Ok(new
            {
                matched = true,
                resolution = new
                {
                    acceptedResolution.Source,
                    acceptedResolution.Confidence
                },
                canonical = new
                {
                    acceptedResolution.CanonicalId,
                    acceptedResolution.CanonicalName,
                    acceptedResolution.Category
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
            candidates = candidates.Select(candidate => new
            {
                candidate.RawText,
                candidate.NormalizedRaw,
                candidate.ProductCore,
                candidate.ExpiresOn,
                candidate.Confidence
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