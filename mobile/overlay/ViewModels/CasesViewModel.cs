using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class CasesViewModel(ApiClient api, NavState nav) : BaseViewModel
{
    public ObservableCollection<CaseSummary> Cases { get; } = new();

    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private bool _isDemo;
    [ObservableProperty] private bool _hasAttention;
    [ObservableProperty] private string _attentionText = "";
    [ObservableProperty] private bool _hasDue;
    [ObservableProperty] private string _dueText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoCases))] private bool _hasCases;

    public bool NoCases => !HasCases;
    public string Greeting => string.IsNullOrWhiteSpace(api.DisplayName) ? "Hello 👋" : $"Hello, {api.DisplayName} 👋";

    [RelayCommand]
    private async Task LoadAsync()
    {
        await Run(async () =>
        {
            await api.RefreshHealthAsync();
            IsDemo = api.IsDemo;

            var list = await api.GetCasesAsync();
            Cases.Clear();
            foreach (var c in list) Cases.Add(c);
            HasCases = Cases.Count > 0;

            int n = Cases.Count(c => c.NeedsAttention);
            HasAttention = n > 0;
            AttentionText = n == 1 ? "1 wound needs your attention" : $"{n} wounds need your attention";

            int due = Cases.Count(c => c.CheckDue && c.LatestTriage != "Emergency");
            HasDue = due > 0;
            DueText = due == 1 ? "1 photo check is due" : $"{due} photo checks are due";
        });
        IsRefreshing = false;
        OnPropertyChanged(nameof(Greeting));
    }

    [RelayCommand]
    private async Task OpenAsync(CaseSummary c)
    {
        nav.CaseId = c.Id;
        await Shell.Current.GoToAsync("detail");
    }

    [RelayCommand]
    private Task NewCheckAsync()
    {
        nav.PreselectCaseId = null;
        return Shell.Current.GoToAsync("//main/capture");
    }

    [RelayCommand] private Task CallEmergencyAsync() => Emergency.CallAsync();
}
