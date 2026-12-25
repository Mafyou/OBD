namespace OBD.Mobile.Lib.UnitTests.Models;

public class UndoableChangeTests
{
    [Fact]
    public async Task TakeBackAsync_ShouldPutThingsBackOnce()
    {
        var putBack = 0;
        UndoableChange change = new(() =>
        {
            putBack++;
            return Task.FromResult(true);
        });

        var first = await change.TakeBackAsync();
        var second = await change.TakeBackAsync();

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        putBack.ShouldBe(1);
        change.IsOver.ShouldBeTrue();
    }

    [Fact]
    public async Task TakeBackAsync_ShouldTellTheScreenThatMadeTheChange_OnlyWhenThingsAreBack()
    {
        var told = 0;
        var back = new UndoableChange(() => Task.FromResult(true)).Then(() => told++);
        var refused = new UndoableChange(() => Task.FromResult(false)).Then(() => told += 10);

        var isBack = await back.TakeBackAsync();
        var isRefusedBack = await refused.TakeBackAsync();

        isBack.ShouldBeTrue();
        isRefusedBack.ShouldBeFalse();
        told.ShouldBe(1);
    }

    [Fact]
    public async Task ForgetAsync_ShouldLetGoOnce_AndCloseTheWayBack()
    {
        var (forgotten, putBack) = (0, 0);
        UndoableChange change = new(
            () =>
            {
                putBack++;
                return Task.FromResult(true);
            },
            () =>
            {
                forgotten++;
                return Task.CompletedTask;
            });

        await change.ForgetAsync();
        await change.ForgetAsync();
        var takenBack = await change.TakeBackAsync();

        forgotten.ShouldBe(1);
        takenBack.ShouldBeFalse();
        putBack.ShouldBe(0);
    }

    [Fact]
    public async Task ForgetAsync_ShouldEraseNothing_OnceTheChangeWasTakenBack()
    {
        var forgotten = 0;
        UndoableChange change = new(() => Task.FromResult(true), () =>
        {
            forgotten++;
            return Task.CompletedTask;
        });

        _ = await change.TakeBackAsync();
        await change.ForgetAsync();

        forgotten.ShouldBe(0);
    }

    [Fact]
    public async Task ForgetAsync_ShouldDoNothing_WhenTheChangeKeptNothingAside()
    {
        UndoableChange change = new(() => Task.FromResult(true));

        await change.ForgetAsync();

        change.IsOver.ShouldBeTrue();
    }
}
