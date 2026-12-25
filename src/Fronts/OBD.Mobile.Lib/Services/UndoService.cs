namespace OBD.Mobile.Lib.Services;

public sealed class UndoService : IUndoService
{
    private UndoOffer? _pending;

    public UndoOffer? Pending => Volatile.Read(ref _pending);

    public event Action<UndoOffer>? Offered;

    public event Action? TakenBack;

    public async Task OfferAsync(string text, UndoableChange? change)
    {
        if (change is null)
            return;

        UndoOffer offer = new(text, change);
        // One toast at a time: the change before it can no longer be taken back, and what it kept aside goes
        if (Interlocked.Exchange(ref _pending, offer) is { } previous)
            await previous.Change.ForgetAsync();

        Offered?.Invoke(offer);
    }

    public async Task<bool> TakeBackAsync(UndoOffer offer)
    {
        _ = Interlocked.CompareExchange(ref _pending, null, offer);
        if (!await offer.Change.TakeBackAsync())
            return false;

        TakenBack?.Invoke();
        return true;
    }

    public async Task ExpireAsync(UndoOffer offer)
    {
        _ = Interlocked.CompareExchange(ref _pending, null, offer);
        await offer.Change.ForgetAsync();
    }
}
