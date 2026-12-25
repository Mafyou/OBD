namespace OBD.Mobile.Views;

/// <summary>
/// The toast of a change that can be taken back (<see cref="IUndoService"/>): what was done, and « Annuler ». It is
/// the snackbar of CommunityToolkit, the one of its toasts that carries an action, and it stays over the page the app
/// goes back to. Once it is gone the change stays for good.
/// </summary>
public static class UndoToast
{
    // The toast takes a moment to leave the screen: its « Annuler » still works meanwhile
    private static readonly TimeSpan Leaving = TimeSpan.FromSeconds(1);

    // Longer for who asked the phone for it (a screen reader, more time to act)
    private static TimeSpan Patience
    {
        get
        {
#if ANDROID
            if (Platform.AppContext.GetSystemService(global::Android.Content.Context.AccessibilityService) is global::Android.Views.Accessibility.AccessibilityManager manager)
            {
                // Android 7 to 9 recommend nothing: the screen reader alone tells who needs more time
                return OperatingSystem.IsAndroidVersionAtLeast(29)
                    ? UndoPatience.For(
                        TimeSpan.FromMilliseconds(manager.GetRecommendedTimeoutMillis(
                            (int)UndoPatience.Usual.TotalMilliseconds,
                            global::Android.Views.Accessibility.ContentMode.Controls | global::Android.Views.Accessibility.ContentMode.Text)),
                        isScreenReaderOn: false)
                    : UndoPatience.For(recommended: null, manager.IsTouchExplorationEnabled);
            }
#endif
            return UndoPatience.For(recommended: null, isScreenReaderOn: false);
        }
    }

    /// <summary>Shows a toast for each change offered from now on.</summary>
    public static void Attach(IUndoService undo) =>
        undo.Offered += offer => MainThread.BeginInvokeOnMainThread(() => _ = ShowAsync(undo, offer));

    private static async Task ShowAsync(IUndoService undo, UndoOffer offer)
    {
        var patience = Patience;
        ISnackbar? toast = null;
        try
        {
            toast = Snackbar.Make(
                offer.Text,
                () => MainThread.BeginInvokeOnMainThread(() => _ = TakeBackAsync(undo, offer)),
                AppResources.GetString("Undo_Action"),
                patience,
                Look());
            await toast.Show();
        }
        catch (Exception)
        {
            // Best effort, as a toast: the change is made, only the way back is not offered
        }

        await Task.Delay(patience + Leaving);
        try
        {
            // On Android 7 to 9 with a screen reader, a toast that carries a button stays until it is taken away: left
            // there, its « Annuler » no longer did anything. Only while this offer is the one on screen: the toast of
            // a newer one is the same view.
            if (toast is not null && ReferenceEquals(undo.Pending, offer))
                await toast.Dismiss();
        }
        catch (Exception)
        {
            // Already gone
        }

        try
        {
            await undo.ExpireAsync(offer);
        }
        catch (Exception)
        {
            // What the change kept aside stays on the phone until the next launch sweeps it
        }
    }

    private static async Task TakeBackAsync(IUndoService undo, UndoOffer offer)
    {
        try
        {
            _ = await undo.TakeBackAsync(offer);
        }
        catch (Exception)
        {
            // The notebook refused: it stays as it is, the change is not taken back
        }
    }

    // In the colour of the header of the app: in the one of the cards it was lost among them
    private static SnackbarOptions Look() => new()
    {
        BackgroundColor = AppColors.Get("AccentDark", Colors.Black),
        TextColor = AppColors.Get("TextPrimary", Colors.White),
        ActionButtonTextColor = AppColors.Get("ColorWhite", Colors.White),
        CornerRadius = new CornerRadius(12),
        Font = Microsoft.Maui.Font.SystemFontOfSize(14),
        ActionButtonFont = Microsoft.Maui.Font.OfSize("GeistSemiBold", 14),
    };
}
