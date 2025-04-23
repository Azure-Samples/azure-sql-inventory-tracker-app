using InventoryManagementAPI.Services;
using InventoryManagementAPI.Utilities;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;
builder.Services.AddSingleton<InventoryService>();
builder.Services.AddSingleton<ImageAnalysisService>();
builder.Services.AddSingleton<TextAnalysisService>();
var app = builder.Build();

app.MapGet("/", () => "This is the Inventory API");
app.MapGet("/items", async (InventoryService service) => await service.GetInventoryItemsAsync());

app.MapPost("/analyze", async (HttpRequest request, ImageAnalysisService imageAnalysisService, TextAnalysisService textAnalysisService, InventoryService inventoryService) =>
{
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


    // Save the file to the server
    //Directory.CreateDirectory("Uploads");
    using var stream = file.OpenReadStream();
    //await file.CopyToAsync(stream);


    try
    {
        // Use the AnalyzeImageAsync method
        var analysisResult = await imageAnalysisService.AnalyzeImageAsync(stream);
        var analyzedText = textAnalysisService.RecognizeEntities(analysisResult);
        var extractedItems = EntityExtractor.ExtractProductAndDate(analyzedText);

        foreach (var product in extractedItems)
        {

            await inventoryService.AddInventoryItemAsync(product);
            Console.WriteLine($"Saved inventory item: {product.ProductName}");
        }

        return Results.Ok();
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error analyzing image: {ex.Message}", statusCode: 500);
    }
});
app.Run();
