using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class SymptomItem(string key, string text) : ObservableObject
{
    public string Key { get; } = key;
    public string Text { get; } = text;
    [ObservableProperty] private bool _isOn;
}

public partial class CaptureViewModel(ApiClient api, NavState nav) : BaseViewModel
{
    private static readonly CaseSummary NewWound = new(Guid.Empty, "➕ New wound", null, DateTime.UtcNow, 0, null, null, null, "");

    public ObservableCollection<CaseSummary> Cases { get; } = new();
    public ObservableCollection<SymptomItem> Symptoms { get; } = new()
    {
        new("bleedingNotStopping", "Bleeding hasn't stopped after 10 minutes of firm pressure"),
        new("deepOrGaping", "It's deep, or the edges gape open"),
        new("embeddedObject", "Something is stuck in the wound"),
        new("numbnessOrCannotMove", "Numbness, or I can't move the area normally"),
        new("spreadingRedness", "Redness is spreading, or there are red streaks"),
        new("pusOrSwelling", "Pus, or swelling that's increasing"),
        new("fever", "I have a fever"),
        new("dirtyOrBite", "Dirty wound, or an animal/human bite"),
        new("tetanusOverFiveYearsOrUnknown", "My tetanus shot was over 5 years ago (or I'm not sure)"),
        new("largeBurn", "Burn: bigger than the palm of my hand"),
        new("burnOnSensitiveArea", "Burn: on face, hands, feet, groin, or over a joint"),
        new("burnBlistersOrWhite", "Burn: blisters, or looks white/charred"),
        new("hasDiabetesOrWeakImmunity", "I have diabetes or a weakened immune system"),
    };

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNewCase))] private CaseSummary? _selectedCase;
    [ObservableProperty] private string _newCaseTitle = "";
    [ObservableProperty] private string? _selectedLocation;
    [ObservableProperty] private bool _trackPain;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PainText))] private double _painValue;
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private bool _dressingChanged;

    public string PainText => $"Pain: {(int)Math.Round(PainValue)} / 10";
    public List<string> Locations { get; } = new()
    {
        "Head / face", "Neck", "Shoulder", "Arm", "Elbow", "Hand / fingers", "Chest", "Abdomen",
        "Back", "Hip", "Leg", "Knee", "Foot / toes", "Other",
    };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoPhoto))] private ImageSource? _photo;
    private byte[]? _photoBytes;

    public bool IsNewCase => SelectedCase is null || SelectedCase.Id == Guid.Empty;
    public bool NoPhoto => Photo is null;

    public async Task RefreshAsync()
    {
        try
        {
            var list = await api.GetCasesAsync();
            Cases.Clear();
            Cases.Add(NewWound);
            foreach (var c in list) Cases.Add(c);
            SelectedCase = Cases.FirstOrDefault(c => c.Id == nav.PreselectCaseId) ?? Cases[0];
        }
        catch (ApiException ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private async Task TakePhotoAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            await Shell.Current.DisplayAlert("No camera", "This device has no camera (the iOS Simulator doesn't). Choose a photo from the library instead.", "OK");
            return;
        }
        try { await Load(await MediaPicker.Default.CapturePhotoAsync()); }
        catch (PermissionException) { Error = "Camera permission was denied. Enable it in Settings."; }
    }

    [RelayCommand]
    private async Task PickPhotoAsync()
    {
        try { await Load(await MediaPicker.Default.PickPhotoAsync()); }
        catch (PermissionException) { Error = "Photo access was denied. Enable it in Settings."; }
    }

    private async Task Load(FileResult? f)
    {
        if (f is null) return;
        using var s = await f.OpenReadAsync();
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        _photoBytes = ms.ToArray();
        var copy = _photoBytes;
        Photo = ImageSource.FromStream(() => new MemoryStream(copy));
        Error = null;
    }

    [RelayCommand]
    private Task AnalyzeAsync() => Run(async () =>
    {
        if (_photoBytes is null) { Error = "Add a photo first."; return; }
        Guid caseId;
        if (IsNewCase)
        {
            var title = string.IsNullOrWhiteSpace(NewCaseTitle) ? $"Wound {DateTime.Now:MMM d}" : NewCaseTitle.Trim();
            caseId = (await api.CreateCaseAsync(title, SelectedLocation)).Id;
        }
        else caseId = SelectedCase!.Id;

        var entry = await api.AddEntryAsync(caseId, _photoBytes, Symptoms.ToDictionary(s => s.Key, s => s.IsOn),
            TrackPain ? (int)Math.Round(PainValue) : null, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(), DressingChanged);
        nav.CaseId = caseId;
        nav.Entry = entry;
        nav.PreselectCaseId = caseId;
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { /* not supported */ }

        _photoBytes = null; Photo = null; NewCaseTitle = ""; SelectedLocation = null;
        TrackPain = false; PainValue = 0; Note = ""; DressingChanged = false;
        foreach (var s in Symptoms) s.IsOn = false;
        await Shell.Current.GoToAsync("result");
    });
}
