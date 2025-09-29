using InventoryTrackerApp.Core.Models;
using InventoryTrackerApp.Core.Services;
using InventoryTrackerApp.Core.Utilities;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;
builder.Services.AddSingleton<InventoryService>();
builder.Services.AddSingleton<ImageAnalysisService>();
builder.Services.AddSingleton<TextAnalysisService>();
var app = builder.Build();

app.MapGet("/", () => "This is the Inventory API");
app.MapGet("/items", async (InventoryService service) => await service.GetInventoryItemsAsync());

app.MapPost("/analyze",
    async (HttpRequest request,
           ImageAnalysisService imageAnalysisService,
           TextAnalysisService textAnalysisService,
           InventoryService inventoryService,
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
        var extractedItems = EntityExtractor.ExtractProductAndDate(analyzedText);

        var matchedProduct = await inventoryService.SearchLexiconAsync(extractedItems);

        if (matchedProduct != null)
        {
            matchedProduct.DateAdded = DateTime.UtcNow;
            await inventoryService.AddInventoryItemAsync(matchedProduct);

            logger.LogInformation("Matched {ProductName} and inserted into inventory.", matchedProduct.ProductName);

            return Results.Ok(new
            {
                matched = true,
                item = new
                {
                    matchedProduct.ProductName,
                    matchedProduct.Category,
                    matchedProduct.ExpirationDate,
                    matchedProduct.DateAdded
                }
            });
        }

        logger.LogInformation("No lexicon matches found for uploaded image.");
        return Results.Ok(new
        {
            matched = false,
            extracted = extractedItems.Select(item => new
            {
                item.ProductName,
                item.Category,
                item.ExpirationDate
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