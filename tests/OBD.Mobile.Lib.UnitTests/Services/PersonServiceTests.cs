namespace OBD.Mobile.Lib.UnitTests.Services;

[Collection("DatabaseTests")]
public class PersonServiceTests
{
    [Fact]
    public async Task GetAllAsyncAndSearchAsync_ShouldFollowTheAlphabet_WhateverTheCaseAndTheAccents()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Person { Name = "Zoé", Position = "Dev" });
        _ = await db.InsertAsync(new Person { Name = "bruno", Position = "Dev" });
        _ = await db.InsertAsync(new Person { Name = "Élodie", Position = "Dev" });
        _ = await db.InsertAsync(new Person { Name = "Alice", Position = "Dev" });
        var service = new PersonService(db);

        var all = await service.GetAllAsync();
        var found = await service.SearchAsync("Dev");

        all.Select(item => item.Name).ShouldBe(["Alice", "bruno", "Élodie", "Zoé"]);
        found.Select(item => item.Name).ShouldBe(["Alice", "bruno", "Élodie", "Zoé"]);
    }

    [Fact]
    public async Task SearchAsync_ShouldSearchNamePositionAndMemo()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Person { Name = "Alice", Position = "Dev", Memo = "Main contact" });
        _ = await db.InsertAsync(new Person { Name = "Bruno", Position = "Manager", Memo = "Other" });

        var service = new PersonService(db);

        var byName = await service.SearchAsync("Alice");
        var byPosition = await service.SearchAsync("Manager");
        var byMemo = await service.SearchAsync("contact");

        byName.Count.ShouldBe(1);
        byPosition.Count.ShouldBe(1);
        byMemo.Count.ShouldBe(1);
    }

    [Fact]
    public async Task CrudMethods_ShouldInsertUpdateGetAndDelete()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var service = new PersonService(db);
        var person = new Person { Name = "Chris", Position = "Junior", Memo = "m" };

        var insertCount = await service.InsertAsync(person);
        person.Position = "Senior";
        var updateCount = await service.UpdateAsync(person);
        var saved = await service.GetAsync(person.Id);
        var deleteCount = await service.DeleteAsync(person);
        var deleted = await service.GetAsync(person.Id);

        insertCount.ShouldBe(1);
        updateCount.ShouldBe(1);
        saved.ShouldNotBeNull();
        saved.Position.ShouldBe("Senior");
        deleteCount.ShouldBe(1);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_ShouldClearTheManagerOfTheWorkHabits_WhenThePersonWasIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var manager = new Person { Name = "Sophie" };
        _ = await db.InsertAsync(manager);
        _ = await db.InsertAsync(new WorkHabits { RemoteWorkDays = "Monday", ManagerId = manager.Id });

        var deleted = await new PersonService(db).DeleteAsync(manager);

        deleted.ShouldBe(1);
        var habits = await new WorkHabitsService(db).GetAsync();
        habits.ShouldNotBeNull();
        habits.ManagerId.ShouldBe(0);
        habits.RemoteWorkDays.ShouldBe("Monday");
    }

    [Fact]
    public async Task DeleteAsync_ShouldKeepTheManager_WhenAnotherPersonIsDeleted()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var manager = new Person { Name = "Sophie" };
        var colleague = new Person { Name = "Thomas" };
        _ = await db.InsertAsync(manager);
        _ = await db.InsertAsync(colleague);
        _ = await db.InsertAsync(new WorkHabits { ManagerId = manager.Id });

        _ = await new PersonService(db).DeleteAsync(colleague);

        (await new WorkHabitsService(db).GetAsync())!.ManagerId.ShouldBe(manager.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldDeleteThePerson_AndBringThemBackAsTheyWere()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var service = new PersonService(db);

        var change = await service.TakeAsync(person);
        var whileDeleted = await service.GetAsync(person.Id);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        whileDeleted.ShouldBeNull();
        takenBack.ShouldBeTrue();
        var back = (await service.GetAsync(person.Id)).ShouldNotBeNull();
        back.Name.ShouldBe("Alice Martin");
        back.Position.ShouldBe("Developer");
        back.SectorId.ShouldBe(sector.Id);
        back.Memo.ShouldBe("Main contact");
        (await service.GetAllAsync()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task TakeAsync_ShouldMakeThePersonTheManagerAgain_WhenTakenBack()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (_, _, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        _ = await db.InsertAsync(new WorkHabits { RegularMeetings = "Daily", ManagerId = person.Id });
        var service = new PersonService(db);

        var change = await service.TakeAsync(person);
        var managerWhileDeleted = (await new WorkHabitsService(db).GetAsync())!.ManagerId;
        _ = await change.ShouldNotBeNull().TakeBackAsync();

        managerWhileDeleted.ShouldBe(0);
        var habits = (await new WorkHabitsService(db).GetAsync()).ShouldNotBeNull();
        habits.ManagerId.ShouldBe(person.Id);
        habits.RegularMeetings.ShouldBe("Daily");
    }

    [Fact]
    public async Task TakeAsync_ShouldLeaveTheManagerChosenSince_WhenTakenBack()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (_, _, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var other = new Person { Name = "Bruno" };
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(new WorkHabits { ManagerId = person.Id });
        var service = new PersonService(db);

        var change = await service.TakeAsync(person);
        var habits = (await new WorkHabitsService(db).GetAsync())!;
        habits.ManagerId = other.Id;
        await new WorkHabitsService(db).SaveAsync(habits);
        _ = await change.ShouldNotBeNull().TakeBackAsync();

        (await new WorkHabitsService(db).GetAsync())!.ManagerId.ShouldBe(other.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldLeaveTheManagerAlone_WhenThePersonWasNotIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (_, _, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        _ = await db.InsertAsync(new WorkHabits { ManagerId = 0 });
        var service = new PersonService(db);

        var change = await service.TakeAsync(person);
        _ = await change.ShouldNotBeNull().TakeBackAsync();

        (await new WorkHabitsService(db).GetAsync())!.ManagerId.ShouldBe(0);
    }

    [Fact]
    public async Task TakeAsync_ShouldGiveNothingToTakeBack_ForAPersonWhoDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();

        var change = await new PersonService(db).TakeAsync(new Person { Id = 404 });

        change.ShouldBeNull();
    }
}
