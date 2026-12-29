using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class CapturePage : ContentPage
{
    private readonly CaptureViewModel _vm;
    public CapturePage(CaptureViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.RefreshAsync(); }
}
