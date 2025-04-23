using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using InventoryTrackerCore.Utilities;
using InventoryTrackerCore.Models;
using InventoryTrackerCore.Services;

class Program
{
    static async Task Main(string[] args)
    {

        var builder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false);

        var configuration = builder.Build();
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<TextAnalysisService>()
            .AddSingleton<ImageAnalysisService>()
            .AddSingleton<InventoryService>()
            .BuildServiceProvider();

        string imagePath = "images/IMG_0245.jpg";

        var imageService = new ImageAnalysisService(configuration);
        var textService = new TextAnalysisService(configuration);

        var inventoryService = new InventoryService(configuration);

        string responseContent = await imageService.AnalyzeImageAsync(imagePath);
        var deserializedObject = JsonSerializer.Deserialize<ImageAnalysisResult>(responseContent);

        string imgResultText = string.Join(Environment.NewLine, 
            deserializedObject.ReadResult.Blocks.SelectMany(b => b.Lines).Select(l => l.Text));

        var entityResults = textService.RecognizeEntities(imgResultText);
       var extractedItems =  EntityExtractor.ExtractProductAndDate(entityResults);

        foreach (var product in extractedItems)
        {

            await inventoryService.AddInventoryItemAsync(product);
            Console.WriteLine($"Saved inventory item: {product.ProductName}");
        }

        Console.Write("Press any key to exit.");
        Console.ReadKey();
    }
}
