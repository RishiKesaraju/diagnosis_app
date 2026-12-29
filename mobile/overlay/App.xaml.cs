using Microsoft.Extensions.DependencyInjection;

namespace WoundAI.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        // App.xaml (theme colors and styles) must finish loading BEFORE AppShell is created,
        // because AppShell.xaml references those resources.
        InitializeComponent();
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new Window(_services.GetRequiredService<AppShell>());
}
