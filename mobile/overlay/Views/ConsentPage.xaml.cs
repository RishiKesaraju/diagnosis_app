using WoundAI.Mobile.ViewModels;
namespace WoundAI.Mobile.Views;

public partial class ConsentPage : ContentPage
{
    public ConsentPage(ConsentViewModel vm) { InitializeComponent(); BindingContext = vm; }
}
