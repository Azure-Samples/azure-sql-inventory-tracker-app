using InventoryManager;
using InventoryManager.Services;
using InventoryManager.Shared.Services;
using Microsoft.Extensions.Logging;
using CommunityToolkit.Maui;

namespace InventoryManager
{
    public class DummyService
    {
        public string SayHello() => "Hello from DI!";
    }

    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });
    
            builder.Services.AddSingleton<DummyService>();


            // Add device-specific services used by the InventoryManager.Shared project
            builder.Services.AddSingleton<IFormFactor, FormFactor>();
            builder.Services.AddSingleton(new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7269/")
            });


            builder.Services.AddMauiBlazorWebView();


#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}