using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class ResultViewModel(ApiClient api, NavState nav) : BaseViewModel
{
    private static readonly string[] LabelChoices = ["Abrasions", "Burns", "Cut", "Ingrown_nails", "Laceration", "Stab_wound", "Not_a_wound"];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title), nameof(Headline), nameof(HeadlineColor),
        nameof(AreaText), nameof(CanCallEmergency), nameof(CanFindCare), nameof(Reasons), nameof(QualityTips), nameof(HasQualityTips), nameof(HasHeatmap), nameof(TopKScores), nameof(IsDemo))]
    private EntryDto? _entry;
    [ObservableProperty] private ImageSource? _displayImage;
    private ImageSource? _photo, _heat;
    [ObservableProperty] private bool _showHeatmap;

    public string Title => Entry is null ? "" :
        Entry.IsConfident ? $"Looks like: {Pretty.Label(Entry.Label)} ({Entry.Confidence:P0})" :
        Entry.LikelyNotAWound ? "This may not be a wound photo" : "Not sure what this is";
    public string Headline => Entry?.TriageHeadline ?? "";
    public Color HeadlineColor => Entry?.TriageLevel switch
    {
        "Emergency" => Color.FromArgb("#C62828"), "SeeDoctor" => Color.FromArgb("#EF6C00"), _ => Color.FromArgb("#2E7D32"),
    };
    public string AreaText => Entry?.AreaCm2 is double a ? $"Measured area: {a:0.##} cm²" : "Not measured. Put a coin next to the wound in the photo, then tap Measure size.";
    public bool CanCallEmergency => Entry?.TriageLevel == "Emergency";
    public bool CanFindCare => Entry?.TriageLevel is "Emergency" or "SeeDoctor";
    public List<string> Reasons => Entry?.Reasons ?? new();
    public List<string> QualityTips => Entry?.Quality?.Tips ?? new();
    public bool HasQualityTips => QualityTips.Count > 0;
    public bool HasHeatmap => Entry?.HasHeatmap == true;
    public List<ClassScoreDto> TopKScores => Entry?.TopK ?? new();
    public bool IsDemo => api.IsDemo;

    public async Task LoadAsync()
    {
        Entry = nav.Entry;
        if (Entry is null) return;
        await Run(async () =>
        {
            var bytes = await api.GetEntryImageAsync(Entry.Id);
            _photo = bytes is null ? null : ImageSource.FromStream(() => new MemoryStream(bytes));
            var hb = Entry.HasHeatmap ? await api.GetEntryHeatmapAsync(Entry.Id) : null;
            _heat = hb is null ? null : ImageSource.FromStream(() => new MemoryStream(hb));
            ApplyImage();
        });
    }

    private void ApplyImage() => DisplayImage = ShowHeatmap && _heat is not null ? _heat : _photo;
    partial void OnShowHeatmapChanged(bool value) => ApplyImage();

    [RelayCommand] private Task CallEmergencyAsync() => Emergency.CallAsync();

    [RelayCommand]
    private Task FindCareAsync() => Launcher.Default.OpenAsync(new Uri("https://www.google.com/maps/search/urgent+care+near+me"));

    [RelayCommand] private Task FirstAidAsync() => Shell.Current.GoToAsync("firstaid");
    [RelayCommand] private Task MeasureAsync() => Shell.Current.GoToAsync("measure");
    [RelayCommand] private Task TimelineAsync() { nav.CaseId = Entry!.CaseId; return Shell.Current.GoToAsync("detail"); }
    [RelayCommand] private Task ChatAsync() { nav.CaseId = Entry!.CaseId; return Shell.Current.GoToAsync("chat"); }

    [RelayCommand]
    private async Task WrongResultAsync()
    {
        if (Entry is null) return;
        var pick = await Shell.Current.DisplayActionSheet("What is it actually?", "Cancel", null, LabelChoices.Select(l => l.Replace('_', ' ')).ToArray());
        if (pick is null || pick == "Cancel") return;
        var label = pick.Replace(' ', '_');
        var consent = await Shell.Current.DisplayAlert("Help improve the app?",
            "May we keep this photo to review and improve the model? You can say no and your correction is still recorded without the photo being used.", "Yes, keep it", "No");
        await Run(() => api.FeedbackAsync(Entry.Id, label, consent));
        if (!HasError) await Shell.Current.DisplayAlert("Thanks", "Your feedback was recorded.", "OK");
    }
}
