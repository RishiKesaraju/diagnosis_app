using CommunityToolkit.Mvvm.ComponentModel;
using WoundAI.Mobile.Services;

namespace WoundAI.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NotBusy))] private bool _busy;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))] private string? _error;

    public bool NotBusy => !Busy;
    public bool HasError => !string.IsNullOrEmpty(Error);

    protected async Task Run(Func<Task> work)
    {
        if (Busy) return;
        Busy = true; Error = null;
        try { await work(); }
        catch (ApiException ex) { Error = ex.Message; }
        catch (Exception ex) { Error = "Something went wrong: " + ex.Message; }
        finally { Busy = false; }
    }
}
