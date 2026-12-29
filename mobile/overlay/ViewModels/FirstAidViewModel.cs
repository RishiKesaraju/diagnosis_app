using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class FirstAidViewModel(NavState nav) : ObservableObject
{
    private List<FirstAidStepDto> _steps = new();
    private IDispatcherTimer? _timer;
    private int _remaining;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Current), nameof(Progress), nameof(CanBack), nameof(NextText), nameof(HasTimer))] private int _index;
    [ObservableProperty] private string _timerText = "";
    [ObservableProperty] private bool _timerRunning;

    public FirstAidStepDto? Current => Index < _steps.Count ? _steps[Index] : null;
    public string Progress => _steps.Count == 0 ? "" : $"Step {Index + 1} of {_steps.Count}";
    public bool CanBack => Index > 0;
    public string NextText => Index >= _steps.Count - 1 ? "Done" : "Next";
    public bool HasTimer => Current?.TimerSeconds is not null;

    public void Load()
    {
        Stop();
        _steps = nav.Entry?.FirstAid ?? new();
        Index = 0;
        OnPropertyChanged(nameof(Current)); OnPropertyChanged(nameof(Progress)); OnPropertyChanged(nameof(NextText)); OnPropertyChanged(nameof(HasTimer));
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        Stop();
        if (Index < _steps.Count - 1) Index++;
        else await Shell.Current.GoToAsync("..");
    }

    [RelayCommand] private void Back() { Stop(); if (Index > 0) Index--; }

    [RelayCommand]
    private async Task SpeakAsync()
    {
        if (Current is null) return;
        try { await TextToSpeech.Default.SpeakAsync($"{Current.Title}. {Current.Detail}"); } catch { /* TTS unavailable */ }
    }

    [RelayCommand]
    private void StartTimer()
    {
        if (Current?.TimerSeconds is not int s) return;
        Stop();
        _remaining = s;
        ShowTime();
        TimerRunning = true;
        _timer = Application.Current!.Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += async (_, _) =>
        {
            _remaining--;
            ShowTime();
            if (_remaining > 0) return;
            Stop();
            TimerText = "Time's up";
            try { await TextToSpeech.Default.SpeakAsync("Timer finished."); } catch { }
        };
        _timer.Start();
    }

    private void ShowTime() => TimerText = $"{_remaining / 60}:{_remaining % 60:00}";

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
        TimerRunning = false;
        if (Current?.TimerSeconds is null) TimerText = "";
    }
}
