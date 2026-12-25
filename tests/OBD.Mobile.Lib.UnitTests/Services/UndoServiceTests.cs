namespace OBD.Mobile.Lib.UnitTests.Services;

public class UndoServiceTests
{
    [Fact]
    public async Task OfferAsync_ShouldShowTheToast_AndKeepTheOfferOpen()
    {
        UndoService service = new();
        List<UndoOffer> shown = [];
        service.Offered += shown.Add;
        UndoableChange change = new(() => Task.FromResult(true));

        await service.OfferAsync("Note supprimée", change);

        var offer = shown.ShouldHaveSingleItem();
        offer.Text.ShouldBe("Note supprimée");
        offer.Change.ShouldBeSameAs(change);
        service.Pending.ShouldBeSameAs(offer);
    }

    [Fact]
    public async Task OfferAsync_ShouldShowNothing_WhenNothingWasChanged()
    {
        UndoService service = new();
        var shown = 0;
        service.Offered += _ => shown++;

        await service.OfferAsync("Note supprimée", null);

        shown.ShouldBe(0);
        service.Pending.ShouldBeNull();
    }

    [Fact]
    public async Task OfferAsync_ShouldEndTheOfferBefore_ForGood()
    {
        UndoService service = new();
        var (firstForgotten, firstPutBack) = (0, 0);
        UndoableChange first = new(
            () =>
            {
                firstPutBack++;
                return Task.FromResult(true);
            },
            () =>
            {
                firstForgotten++;
                return Task.CompletedTask;
            });
        UndoOffer? firstOffer = null;
        service.Offered += offer => firstOffer ??= offer;
        await service.OfferAsync("Première", first);

        await service.OfferAsync("Seconde", new UndoableChange(() => Task.FromResult(true)));
        var takenBack = await service.TakeBackAsync(firstOffer.ShouldNotBeNull());

        firstForgotten.ShouldBe(1);
        takenBack.ShouldBeFalse();
        firstPutBack.ShouldBe(0);
        service.Pending.ShouldNotBeNull().Text.ShouldBe("Seconde");
    }

    [Fact]
    public async Task TakeBackAsync_ShouldPutThingsBack_AndTellTheLists()
    {
        UndoService service = new();
        var (putBack, told) = (0, 0);
        service.TakenBack += () => told++;
        await service.OfferAsync("Note supprimée", new UndoableChange(() =>
        {
            putBack++;
            return Task.FromResult(true);
        }));
        var offer = service.Pending.ShouldNotBeNull();

        var first = await service.TakeBackAsync(offer);
        var second = await service.TakeBackAsync(offer);

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        putBack.ShouldBe(1);
        told.ShouldBe(1);
        service.Pending.ShouldBeNull();
    }

    [Fact]
    public async Task TakeBackAsync_ShouldNotTellTheLists_WhenThingsCouldNotBePutBack()
    {
        UndoService service = new();
        var told = 0;
        service.TakenBack += () => told++;
        await service.OfferAsync("Note supprimée", new UndoableChange(() => Task.FromResult(false)));

        var takenBack = await service.TakeBackAsync(service.Pending.ShouldNotBeNull());

        takenBack.ShouldBeFalse();
        told.ShouldBe(0);
    }

    [Fact]
    public async Task ExpireAsync_ShouldLetTheChangeGo_OnceTheToastIsGone()
    {
        UndoService service = new();
        var forgotten = 0;
        await service.OfferAsync("Note supprimée", new UndoableChange(() => Task.FromResult(true), () =>
        {
            forgotten++;
            return Task.CompletedTask;
        }));
        var offer = service.Pending.ShouldNotBeNull();

        await service.ExpireAsync(offer);
        var takenBack = await service.TakeBackAsync(offer);

        forgotten.ShouldBe(1);
        takenBack.ShouldBeFalse();
        service.Pending.ShouldBeNull();
    }

    [Fact]
    public async Task ExpireAsync_ShouldLeaveANewerOfferOpen()
    {
        UndoService service = new();
        await service.OfferAsync("Première", new UndoableChange(() => Task.FromResult(true)));
        var first = service.Pending.ShouldNotBeNull();
        await service.OfferAsync("Seconde", new UndoableChange(() => Task.FromResult(true)));

        // The toast of the first one ends after the second one is on screen
        await service.ExpireAsync(first);

        service.Pending.ShouldNotBeNull().Text.ShouldBe("Seconde");
        (await service.TakeBackAsync(service.Pending!)).ShouldBeTrue();
    }
}
