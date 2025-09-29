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

app.MapPost("/analyze", async (HttpRequest request, ImageAnalysisService imageAnalysisService, TextAnalysisService textAnalysisService, InventoryService inventoryService, ILogger<Program> logger) =>
{

    logger.LogInformation("Received /analyze request with length {Length}", request.ContentLength);

    if (!request.HasFormContentType)
    {
        return Results.BadRequest("Invalid content type.");
    }

    var form = await request.ReadFormAsync();
    var file = form.Files["file"];

    if (file == null || file.Length == 0)
    {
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

        }
        else
        {
            //user decides which one to select

            return Results.Ok();

        }


        return Results.Ok();
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error analyzing image: {ex.Message}", statusCode: 500);
    }
});
app.Run();
