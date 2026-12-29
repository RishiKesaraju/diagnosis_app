using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class CaseDetailViewModel(ApiClient api, NavState nav) : BaseViewModel
{
    public ObservableCollection<EntryDto> Entries { get; } = new();
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _trendMessage = "";
    [ObservableProperty] private string _trendTitle = "";
    [ObservableProperty] private IDrawable? _sparkline;
    [ObservableProperty] private bool _hasSparkline;
    public ObservableCollection<string> Alerts { get; } = new();
    [ObservableProperty] private bool _hasAlerts;
    [ObservableProperty] private bool _hasCompare;
    [ObservableProperty] private ImageSource? _beforeImage;
    [ObservableProperty] private ImageSource? _afterImage;
    [ObservableProperty] private string _beforeLabel = "";
    [ObservableProperty] private string _afterLabel = "";

    public async Task LoadAsync()
    {
        await Run(async () =>
        {
            var d = await api.GetCaseAsync(nav.CaseId);
            Title = d.Title;
            Entries.Clear();
            foreach (var e in d.Entries.AsEnumerable().Reverse()) Entries.Add(e);   // newest first
            TrendTitle = d.Trend.Trend switch
            {
                "Improving" => "📉 Healing: improving", "Worsening" => "📈 Getting larger", "Stalled" => "⏸ Not healing as expected",
                "Stable" => "➖ Stable", _ => "Healing trend",
            };
            TrendMessage = d.Trend.Message;

            Alerts.Clear();
            foreach (var a in d.Alerts ?? new()) Alerts.Add(a);
            HasAlerts = Alerts.Count > 0;

            HasCompare = d.Entries.Count >= 2;
            if (HasCompare)
            {
                var first = d.Entries.First(); var last = d.Entries.Last();
                BeforeLabel = $"First: {first.TimelineTitle}"; AfterLabel = $"Latest: {last.TimelineTitle}";
                var b1 = await api.GetEntryImageAsync(first.Id);
                var b2 = await api.GetEntryImageAsync(last.Id);
                BeforeImage = b1 is null ? null : ImageSource.FromStream(() => new MemoryStream(b1));
                AfterImage = b2 is null ? null : ImageSource.FromStream(() => new MemoryStream(b2));
            }
            var areas = d.Entries.Where(e => e.AreaCm2.HasValue).Select(e => e.AreaCm2!.Value).ToList();
            HasSparkline = areas.Count >= 2;
            Sparkline = HasSparkline ? new TrendDrawable(areas) : null;
        });
    }

    [RelayCommand]
    private async Task OpenEntryAsync(EntryDto e)
    {
        nav.Entry = e;
        await Shell.Current.GoToAsync("result");
    }

    [RelayCommand]
    private Task AddCheckAsync()
    {
        nav.PreselectCaseId = nav.CaseId;
        return Shell.Current.GoToAsync("//main/capture");
    }

    [RelayCommand] private Task ChatAsync() => Shell.Current.GoToAsync("chat");

    [RelayCommand]
    private Task ShareReportAsync() => Run(async () =>
    {
        var pdf = await api.GetReportAsync(nav.CaseId) ?? throw new ApiException("Couldn't create the report.");
        var path = Path.Combine(FileSystem.CacheDirectory, $"wound-report-{DateTime.Now:yyyyMMdd}.pdf");
        await File.WriteAllBytesAsync(path, pdf);
        await Share.Default.RequestAsync(new ShareFileRequest { Title = "Wound report", File = new ShareFile(path) });
    });

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!await Shell.Current.DisplayAlert("Delete this wound?", "All photos, notes and chat for it will be permanently deleted.", "Delete", "Cancel")) return;
        await Run(async () =>
        {
            await api.DeleteCaseAsync(nav.CaseId);
            await Shell.Current.GoToAsync("..");
        });
    }
}
