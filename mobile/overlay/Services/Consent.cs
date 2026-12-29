namespace WoundAI.Mobile.Services;

public static class Consent
{
    public static bool Accepted
    {
        get => Preferences.Get("consent_v1", false);
        set => Preferences.Set("consent_v1", value);
    }
}

public static class Emergency
{
    public static async Task CallAsync()
    {
        if (!await Shell.Current.DisplayAlert("Call emergency services?", "This opens your phone's dialer.", "Call 911", "Cancel")) return;
        if (PhoneDialer.Default.IsSupported) PhoneDialer.Default.Open("911");
        else await Shell.Current.DisplayAlert("Can't dial from this device", "Call your local emergency number from a phone.", "OK");
    }
}
