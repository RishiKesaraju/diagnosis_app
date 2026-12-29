using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class AuthViewModel(ApiClient api) : BaseViewModel
{
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _displayName = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SubmitText), nameof(ToggleText))] private bool _isRegister;

    public string SubmitText => IsRegister ? "Create account" : "Sign in";
    public string ToggleText => IsRegister ? "I already have an account" : "Create an account";

    [RelayCommand] private void Toggle() { IsRegister = !IsRegister; Error = null; }

    [RelayCommand]
    private Task SubmitAsync() => Run(async () =>
    {
        if (IsRegister) await api.RegisterAsync(Email, Password, DisplayName);
        else await api.LoginAsync(Email, Password);
        Password = "";
        await Shell.Current.GoToAsync(Consent.Accepted ? "//main/cases" : "//consent");
    });
}
