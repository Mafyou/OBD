namespace OBD.Mobile.Lib.Models;

/// <summary>
/// Something just done that may still be taken back with « Annuler »: a deletion, a move. It is taken back once
/// (<see cref="TakeBackAsync"/>), or let go for good once the offer is over (<see cref="ForgetAsync"/>): what a deletion
/// kept aside to be able to come back, the file of a photo, is erased then.
/// </summary>
public sealed class UndoableChange(Func<Task<bool>> takeBack, Func<Task>? forget = null)
{
    private int _isOver;
    private Action? _afterTakenBack;

    /// <summary>Taken back or let go: nothing more can be done with it.</summary>
    public bool IsOver => Volatile.Read(ref _isOver) is 1;

    /// <summary>
    /// What the screen that made the change does once it is taken back: the copy of the record it holds follows.
    /// </summary>
    public UndoableChange Then(Action afterTakenBack)
    {
        _afterTakenBack += afterTakenBack;
        return this;
    }

    /// <summary>Puts things back as they were; false when it is over already, or when they can no longer be put back.</summary>
    public async Task<bool> TakeBackAsync()
    {
        if (Interlocked.Exchange(ref _isOver, 1) is 1 || !await takeBack())
            return false;

        _afterTakenBack?.Invoke();
        return true;
    }

    /// <summary>The change stays for good; nothing when it is over already.</summary>
    public async Task ForgetAsync()
    {
        if (Interlocked.Exchange(ref _isOver, 1) is 0 && forget is not null)
            await forget();
    }
}
