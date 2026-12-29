using Microsoft.Extensions.Logging;
using WoundAI.Mobile.Services;
using WoundAI.Mobile.ViewModels;
using WoundAI.Mobile.Views;

namespace WoundAI.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(f =>
        {
            f.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            f.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
        });

        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<NavState>();
        builder.Services.AddSingleton<AppShell>();

        builder.Services.AddTransient<AuthViewModel>();      builder.Services.AddTransient<AuthPage>();
        builder.Services.AddTransient<CasesViewModel>();     builder.Services.AddTransient<CasesPage>();
        builder.Services.AddTransient<CaptureViewModel>();   builder.Services.AddTransient<CapturePage>();
        builder.Services.AddTransient<ResultViewModel>();    builder.Services.AddTransient<ResultPage>();
        builder.Services.AddTransient<FirstAidViewModel>();  builder.Services.AddTransient<FirstAidPage>();
        builder.Services.AddTransient<ChatViewModel>();      builder.Services.AddTransient<ChatPage>();
        builder.Services.AddTransient<CaseDetailViewModel>();builder.Services.AddTransient<CaseDetailPage>();
        builder.Services.AddTransient<SettingsViewModel>();  builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<ConsentViewModel>();   builder.Services.AddTransient<ConsentPage>();
        builder.Services.AddTransient<MeasurePage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
