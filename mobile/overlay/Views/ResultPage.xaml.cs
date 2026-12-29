using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class ResultPage : ContentPage
{
    private readonly ResultViewModel _vm;
    public ResultPage(ResultViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.LoadAsync(); }
}
