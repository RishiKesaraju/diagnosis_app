using WoundAI.Mobile.Services;
using WoundAI.Mobile.Views;

namespace WoundAI.Mobile;

public partial class AppShell : Shell
{
    public AppShell(ApiClient api)
    {
        InitializeComponent();
        Routing.RegisterRoute("result", typeof(ResultPage));
        Routing.RegisterRoute("detail", typeof(CaseDetailPage));
        Routing.RegisterRoute("chat", typeof(ChatPage));
        Routing.RegisterRoute("firstaid", typeof(FirstAidPage));
        Routing.RegisterRoute("measure", typeof(MeasurePage));

        api.SessionExpired += () => MainThread.BeginInvokeOnMainThread(async () => await GoToAsync("//auth"));
        Loaded += async (_, _) =>
        {
            await api.InitAsync();
            if (api.IsLoggedIn) await GoToAsync(Consent.Accepted ? "//main/cases" : "//consent");
        };
    }
}
