namespace OBD.Mobile.Lib.UnitTests.Models;

public class MoveTargetsTests
{
    [Fact]
    public void Of_ShouldOfferEverySectorButTheOneOfTheNote_InTheirOrder()
    {
        List<Sector> sectors = [new() { Id = 1, Name = "Design" }, new() { Id = 2, Name = "Produit" }, new() { Id = 3, Name = "RH" }];

        var targets = MoveTargets.Of(sectors, currentSectorId: 2);

        targets.IsEmpty.ShouldBeFalse();
        targets.Names.ShouldBe(["Design", "RH"]);
        targets.Named("RH").ShouldNotBeNull().Id.ShouldBe(3);
    }

    [Fact]
    public void Of_ShouldBeEmpty_WhenTheNoteIsInTheOnlySector()
    {
        var targets = MoveTargets.Of([new() { Id = 1, Name = "Design" }], currentSectorId: 1);

        targets.IsEmpty.ShouldBeTrue();
        targets.Names.ShouldBeEmpty();
    }

    [Fact]
    public void Of_ShouldTellTwoSectorsOfTheSameNameApart()
    {
        List<Sector> sectors = [new() { Id = 1, Name = "Design" }, new() { Id = 2, Name = "Équipe" }, new() { Id = 3, Name = "Équipe" }];

        var targets = MoveTargets.Of(sectors, currentSectorId: 1);

        targets.Names.ShouldBe(["Équipe · 2", "Équipe · 3"]);
        targets.Named("Équipe · 3").ShouldNotBeNull().Id.ShouldBe(3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Annuler")]
    [InlineData("Inconnu")]
    public void Named_ShouldBeNoSector_ForAnythingElseThanAnOfferedName(string? chosen)
    {
        var targets = MoveTargets.Of([new() { Id = 1, Name = "Design" }, new() { Id = 2, Name = "Produit" }], currentSectorId: 1);

        targets.Named(chosen).ShouldBeNull();
    }

    [Theory]
    [InlineData("Design", "Design")]
    [InlineData("  Recherche\net développement ", "Recherche et développement")]
    [InlineData("Direction des systèmes d'information et du numérique", "Direction des systèmes d'infor…")]
    public void ToastName_ShouldStayOnOneShortLine(string name, string expected) =>
        MoveTargets.ToastName(new Sector { Name = name }).ShouldBe(expected);
}
