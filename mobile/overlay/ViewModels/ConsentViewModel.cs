using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class ConsentViewModel : ObservableObject
{
    [ObservableProperty] private bool _agreed;

    [RelayCommand]
    private async Task ContinueAsync()
    {
        if (!Agreed) return;
        Consent.Accepted = true;
        await Shell.Current.GoToAsync("//main/cases");
    }
}
