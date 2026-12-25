namespace OBD.Mobile.Lib.UnitTests.Models;

public class UndoPatienceTests
{
    [Fact]
    public void For_ShouldBeTheUsualTime_WhenThePhoneCannotSayAndNoScreenReaderIsOn() =>
        UndoPatience.For(recommended: null, isScreenReaderOn: false).ShouldBe(TimeSpan.FromSeconds(6));

    [Fact]
    public void For_ShouldGiveAScreenReaderMoreTime_WhenThePhoneCannotSay() =>
        // Android 7 to 9: the toast stays until the app takes it away, its « Annuler » has to work as long
        UndoPatience.For(recommended: null, isScreenReaderOn: true).ShouldBe(TimeSpan.FromSeconds(30));

    [Theory]
    [InlineData(10, 10)]
    [InlineData(120, 120)]
    [InlineData(6, 6)]
    [InlineData(2, 6)]
    public void For_ShouldFollowThePhone_AndNeverBeShorterThanTheUsualTime(int recommendedSeconds, int expectedSeconds) =>
        UndoPatience.For(TimeSpan.FromSeconds(recommendedSeconds), isScreenReaderOn: true).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
}
