using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class FirstAidPage : ContentPage
{
    private readonly FirstAidViewModel _vm;
    public FirstAidPage(FirstAidViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override void OnAppearing() { base.OnAppearing(); _vm.Load(); }
    protected override void OnDisappearing() { base.OnDisappearing(); _vm.Stop(); }
}
