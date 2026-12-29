using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WoundAI.Mobile.Models;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public partial class ChatViewModel(ApiClient api, NavState nav) : BaseViewModel
{
    public ObservableCollection<ChatMessageDto> Messages { get; } = new();
    [ObservableProperty] private string _draft = "";
    [ObservableProperty] private bool _showSuggestions = true;

    public List<string> Suggestions { get; } = new()
    {
        "Is this normal for how it looks?",
        "How should I clean and cover it?",
        "What signs mean I should see a doctor?",
        "How long will it take to heal?",
    };
    public event Action? ScrollToEnd;

    public async Task LoadAsync()
    {
        await Run(async () =>
        {
            var history = await api.GetChatAsync(nav.CaseId);
            Messages.Clear();
            foreach (var m in history) Messages.Add(m);
            ShowSuggestions = Messages.Count <= 1;
            if (Messages.Count == 0)
                Messages.Add(new ChatMessageDto("assistant",
                    "Hi! I can answer first-aid questions about this wound, like what to expect, how to care for it, or when to get help. I'm not a doctor and can't diagnose.", DateTime.UtcNow));
        });
        ScrollToEnd?.Invoke();
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        var text = Draft.Trim();
        if (text.Length == 0 || Busy) return;
        Draft = "";
        ShowSuggestions = false;
        Messages.Add(new ChatMessageDto("user", text, DateTime.UtcNow));
        ScrollToEnd?.Invoke();
        await Run(async () =>
        {
            var r = await api.SendChatAsync(nav.CaseId, text);
            Messages.Add(new ChatMessageDto("assistant", r.Reply, DateTime.UtcNow));
        });
        ScrollToEnd?.Invoke();
    }

    [RelayCommand]
    private async Task AskAsync(string question)
    {
        Draft = question;
        await SendAsync();
    }
}
