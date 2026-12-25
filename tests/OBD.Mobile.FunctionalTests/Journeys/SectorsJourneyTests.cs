namespace OBD.Mobile.FunctionalTests.Journeys;

/// <summary>Settings → sectors: the user adds a sector, renames it and deletes it.</summary>
[Collection(AppCollection.Name)]
public class SectorsJourneyTests
{
    [Fact]
    public async Task NewSector_ShouldBeSaved_AndListedWithTheNotes()
    {
        // Arrange
        using var app = new AppSession();
        var parameters = app.Get<ParametersViewModel>();
        await parameters.OpenSectorDetailCommand.ExecuteAsync(null);
        var details = app.Get<SectorDetailsViewModel>();
        details.SectorId = 0;

        // Act
        details.Sector.Name = "Finance";
        await details.SaveCommand.ExecuteAsync(null);
        var notes = app.Get<NotesViewModel>();
        await notes.LoadSectorsCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.Routes.ShouldBe([$"{nameof(SectorDetailsPage)}?id=0", ".."]);
        details.IsNew.ShouldBeTrue();
        notes.Sectors.ShouldHaveSingleItem().Name.ShouldBe("Finance");
    }

    [Fact]
    public async Task ExistingSector_ShouldBeRenamed_WithoutTheReappliedQueryReplacingTheForm()
    {
        // Arrange
        using var app = new AppSession();
        var sector = new Sector { Name = "Finance" };
        _ = await app.Get<ISectorService>().InsertAsync(sector);
        var details = app.Get<SectorDetailsViewModel>();
        details.SectorId = sector.Id;
        await Eventually.HappensAsync(() => details.PageTitle == "Finance", "the sector to load");

        // Act: a popup closed over the page makes Shell apply the query again
        details.Sector.Name = "Finance & Achats";
        details.SectorId = sector.Id;
        await details.SaveCommand.ExecuteAsync(null);

        // Assert
        details.IsNew.ShouldBeFalse();
        (await app.Get<ISectorService>().GetAsync(sector.Id)).ShouldNotBeNull().Name.ShouldBe("Finance & Achats");
        (await app.Get<ISectorService>().GetAllAsync()).Count.ShouldBe(1);
        AppSession.LastRoute.ShouldBe("..");
    }

    [Fact]
    public async Task SectorWithoutName_ShouldNeitherBeSavedNorCloseThePage()
    {
        // Arrange
        using var app = new AppSession();
        var details = app.Get<SectorDetailsViewModel>();
        details.SectorId = 0;

        // Act
        details.Sector.Name = "   ";
        await details.SaveCommand.ExecuteAsync(null);

        // Assert
        (await app.Get<ISectorService>().GetAllAsync()).ShouldBeEmpty();
        AppPlatform.Routes.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletedSector_ShouldLeaveTheList()
    {
        // Arrange
        using var app = new AppSession();
        var kept = new Sector { Name = "Produit" };
        var removed = new Sector { Name = "Ancien service" };
        _ = await app.Get<ISectorService>().InsertAsync(kept);
        _ = await app.Get<ISectorService>().InsertAsync(removed);
        var parameters = app.Get<ParametersViewModel>();
        await parameters.LoadCommand.ExecuteAsync(null);
        await parameters.OpenSectorDetailCommand.ExecuteAsync(parameters.Sectors.Single(s => s.Name == "Ancien service"));
        var details = app.Get<SectorDetailsViewModel>();
        details.SectorId = removed.Id;
        await Eventually.HappensAsync(() => !details.IsNew, "the sector to load");

        // Act
        await details.DeleteCommand.ExecuteAsync(null);
        await parameters.LoadCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.Routes.ShouldBe([$"{nameof(SectorDetailsPage)}?id={removed.Id}", ".."]);
        parameters.Sectors.ShouldHaveSingleItem().Name.ShouldBe("Produit");
    }

    [Fact]
    public async Task DeletedSector_ShouldComeBackWithItsNotesAndPeople_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var removed = new Sector { Name = "Ancien service" };
        _ = await app.Get<ISectorService>().InsertAsync(removed);
        var note = new Note { SectorId = removed.Id, Title = "Rituels", Content = "Démo le jeudi" };
        var secret = new Note { SectorId = removed.Id, Content = "Départs prévus" };
        _ = await app.Get<INoteService>().InsertAsync(note);
        _ = await app.Get<INoteService>().InsertAsync(secret);
        _ = await app.Get<INoteService>().SetSensitiveAsync(secret.Id, isSensitive: true);
        var lead = new Person { Name = "Karim Benali", Position = "Lead", SectorId = removed.Id };
        _ = await app.Get<IPersonService>().InsertAsync(lead);
        await app.Get<IWorkHabitsService>().SaveAsync(new WorkHabits { ManagerId = lead.Id });
        var parameters = app.Get<ParametersViewModel>();
        await parameters.LoadCommand.ExecuteAsync(null);
        var details = app.Get<SectorDetailsViewModel>();
        details.SectorId = removed.Id;
        await Eventually.HappensAsync(() => !details.IsNew, "the sector to load");

        // Act
        await details.DeleteCommand.ExecuteAsync(null);
        var toast = app.UndoToast;
        await parameters.LoadCommand.ExecuteAsync(null);
        var (sectorsWhileDeleted, personsWhileDeleted) = (parameters.Sectors.Count, parameters.Persons.Count);
        // Typed after the deletion, not saved yet: it must survive « Annuler »
        parameters.WorkHabits.RegularMeetings = "Point le lundi";
        var undone = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => parameters.Sectors.Count is 1 && parameters.SelectedManager is not null, "the sector back in the settings");

        // Assert
        toast.ShouldBe(AppResources.GetString("Undo_SectorDeleted"));
        (sectorsWhileDeleted, personsWhileDeleted).ShouldBe((0, 0));
        undone.ShouldBeTrue();
        parameters.Sectors.ShouldHaveSingleItem().Id.ShouldBe(removed.Id);
        parameters.Persons.ShouldHaveSingleItem().Id.ShouldBe(lead.Id);
        parameters.SelectedManager.ShouldNotBeNull().Id.ShouldBe(lead.Id);
        parameters.WorkHabits.RegularMeetings.ShouldBe("Point le lundi");
        (await app.Get<INoteService>().GetBySectorAsync(removed.Id)).ShouldHaveSingleItem().Title.ShouldBe("Rituels");
        (await app.Get<INoteService>().GetSensitiveAsync()).ShouldHaveSingleItem().Content.ShouldBe("Départs prévus");
        (await app.Get<IWorkHabitsService>().GetAsync()).ShouldNotBeNull().ManagerId.ShouldBe(lead.Id);
    }
}
