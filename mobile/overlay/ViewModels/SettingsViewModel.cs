using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class SettingsViewModel(ApiClient api) : BaseViewModel
{
    [ObservableProperty] private string _apiUrl = api.BaseUrl;
    [ObservableProperty] private string _status = "";
    public string SignedInAs => api.IsLoggedIn ? $"Signed in as {api.Email}" : "Not signed in";

    public void Refresh() { ApiUrl = api.BaseUrl; OnPropertyChanged(nameof(SignedInAs)); }

    [RelayCommand]
    private Task SaveAndTestAsync() => Run(async () =>
    {
        api.BaseUrl = ApiUrl;
        Status = "Checking…";
        var json = await api.HealthAsync();
        Status = "✅ Connected. " + json;
    });

    [RelayCommand]
    private async Task LogoutAsync()
    {
        await api.LogoutAsync();
        await Shell.Current.GoToAsync("//auth");
    }

    [RelayCommand]
    private async Task DeleteAccountAsync()
    {
        if (!await Shell.Current.DisplayAlert("Delete your account?", "This permanently deletes your account, every wound, photo and chat. It can't be undone.", "Delete everything", "Cancel")) return;
        await Run(async () =>
        {
            await api.DeleteAccountAsync();
            await Shell.Current.GoToAsync("//auth");
        });
    }
}
