namespace OBD.Mobile.Views;

/// <summary>
/// Check of the holder of the phone in front of the sensitive notes, wherever they are shown or leave the app: the
/// fingerprint or the face, or the code of the phone for whoever has set up neither.
/// </summary>
public static class SensitiveAccess
{
    /// <summary>
    /// True once the user is authenticated. A phone without any lock proves nothing: refused, and it is said why.
    /// </summary>
    public static async Task<bool> AuthenticateAsync()
    {
        var isAvailable = await CrossFingerprint.Current.IsAvailableAsync(allowAlternativeAuthentication: true);
        if (!isAvailable)
        {
            await Dialogs.AlertAsync(
                AppResources.GetString("Notes_NotAvailableTitle"),
                AppResources.GetString("Notes_BiometricsUnavailableMessage"),
                AppResources.GetString("Common_Ok"));
            return false;
        }

        var request = new AuthenticationRequestConfiguration(
            AppResources.GetString("Notes_SensitiveAuthTitle"),
            AppResources.GetString("Notes_SensitiveAuthReason"))
        {
            AllowAlternativeAuthentication = true
        };
        var result = await CrossFingerprint.Current.AuthenticateAsync(request);
        return result.Authenticated;
    }
}
