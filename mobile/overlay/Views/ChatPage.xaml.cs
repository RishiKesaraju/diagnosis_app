using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class ChatPage : ContentPage
{
    private readonly ChatViewModel _vm;
    public ChatPage(ChatViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _vm.ScrollToEnd += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_vm.Messages.Count > 0) List.ScrollTo(_vm.Messages.Count - 1, position: ScrollToPosition.End, animate: true);
        });
    }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.LoadAsync(); }
}
