using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _vm;
    public SettingsPage(SettingsViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); _vm.Refresh(); }
}
