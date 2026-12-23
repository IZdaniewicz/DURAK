using System.Text.Json;
using Durak.Application;
using Durak.Infrastructure;

namespace Durak.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif
        using Stream stream = typeof(MauiProgram).Assembly
            .GetManifestResourceStream("Durak.Maui.clientsettings.json")!;
        ClientSettings settings = JsonSerializer.Deserialize(stream, ApiJson.Default.ClientSettings)!;

        if (settings.UseMock)
        {
            builder.Services.AddScoped<IDurakApiClient, MockDurakApiClient>();
        }
        else
        {
            builder.Services.AddSingleton(_ => new HttpClient
            {
                BaseAddress = settings.GetBaseUri(),
                Timeout = TimeSpan.FromSeconds(15)
            });
            builder.Services.AddScoped<IDurakApiClient, HttpDurakApiClient>();
        }

        builder.Services.AddScoped<GameSession>();
        return builder.Build();
    }
}
