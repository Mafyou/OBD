namespace OBD.Mobile.Lib.Models;

/// <summary>
/// How long the toast of a change that can be taken back stays, and its « Annuler » with it: the time the phone
/// recommends for who asked it for more (Android 10 and later), never less than the usual one. Android 7 to 9 cannot
/// say: there a screen reader gets a longer time, since the toast stays on screen until the app takes it away.
/// </summary>
public static class UndoPatience
{
    public static readonly TimeSpan Usual = TimeSpan.FromSeconds(6);

    public static readonly TimeSpan WithScreenReader = TimeSpan.FromSeconds(30);

    /// <param name="recommended">What the phone recommends for a message with a button; null when it cannot say.</param>
    /// <param name="isScreenReaderOn">The screen is explored by touch, read aloud.</param>
    public static TimeSpan For(TimeSpan? recommended, bool isScreenReaderOn) => recommended switch
    {
        { } asked when asked > Usual => asked,
        { } => Usual,
        null when isScreenReaderOn => WithScreenReader,
        null => Usual,
    };
}
