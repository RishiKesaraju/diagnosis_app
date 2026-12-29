using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class CasesPage : ContentPage
{
    private readonly CasesViewModel _vm;
    public CasesPage(CasesViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.LoadCommand.ExecuteAsync(null); }
}
