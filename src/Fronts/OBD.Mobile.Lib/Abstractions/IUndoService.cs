namespace OBD.Mobile.Lib.Abstractions;

/// <summary>
/// The one change that can still be taken back. A screen offers it (<see cref="OfferAsync"/>) once it is made, the app
/// shows it on a toast with « Annuler » (<see cref="Offered"/>), and the lists on screen read the notebook again when
/// it is taken back (<see cref="TakenBack"/>).
/// </summary>
public interface IUndoService
{
    /// <summary>The offer still open, if any.</summary>
    UndoOffer? Pending { get; }

    /// <summary>A change was made that can be taken back: the toast to show.</summary>
    event Action<UndoOffer>? Offered;

    /// <summary>A change was taken back: what the lists show is no longer what the notebook holds.</summary>
    event Action? TakenBack;

    /// <summary>
    /// Offers to take <paramref name="change"/> back, in place of the offer before it, which is over. Nothing for
    /// null: nothing was changed.
    /// </summary>
    Task OfferAsync(string text, UndoableChange? change);

    /// <summary>« Annuler »: false when the offer is over, or when things could not be put back.</summary>
    Task<bool> TakeBackAsync(UndoOffer offer);

    /// <summary>The toast is gone: the change stays.</summary>
    Task ExpireAsync(UndoOffer offer);
}
