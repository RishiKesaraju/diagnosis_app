using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class CaseDetailPage : ContentPage
{
    private readonly CaseDetailViewModel _vm;
    public CaseDetailPage(CaseDetailViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.LoadAsync(); }
}
