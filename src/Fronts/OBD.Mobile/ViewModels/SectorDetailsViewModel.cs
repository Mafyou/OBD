namespace OBD.Mobile.ViewModels;

[QueryProperty(nameof(SectorId), "id")]
public partial class SectorDetailsViewModel(ISectorService sectorService, IUndoService undoService) : ObservableObject
{
    [ObservableProperty]
    public partial Sector Sector { get; set; } = new();

    [ObservableProperty]
    public partial bool IsNew { get; set; } = true;

    [ObservableProperty]
    public partial string PageTitle { get; set; } = AppResources.GetString("SectorDetails_NewTitle");

    // Shell applies the query of the route again each time the page comes back to the front, a popup closed among
    // others ("Cancel" on the delete confirmation): only the first application chooses the sector, or the form being
    // edited would be replaced. The page and its view model are built for each visit.
    private bool _isQueryApplied;

    public int SectorId
    {
        set
        {
            if (_isQueryApplied) return;

            _isQueryApplied = true;
            _ = LoadAsync(value);
        }
    }

    private async Task LoadAsync(int id)
    {
        if (id is 0)
        {
            Sector = new Sector();
            IsNew = true;
            PageTitle = AppResources.GetString("SectorDetails_NewTitle");
        }
        else
        {
            Sector = await sectorService.GetAsync(id) ?? new Sector();
            IsNew = false;
            PageTitle = Sector.Name;
        }
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(Sector.Name))
            return;

        if (IsNew)
            await sectorService.InsertAsync(Sector);
        else
            await sectorService.UpdateAsync(Sector);

        await Shell.Current.GoToAsync("..");
    }

    /// <summary>The notes and people deleted with the sector, for the confirmation.</summary>
    public Task<SectorContents> GetContentsAsync() => sectorService.GetContentsAsync(Sector.Id);

    [RelayCommand]
    private async Task DeleteAsync(CancellationToken stoppingToken)
    {
        var deletion = await sectorService.TakeAsync(Sector);
        await Shell.Current.GoToAsync("..");
        // Said over the list the sector left, with the way back for it and all it held
        await undoService.OfferAsync(AppResources.GetString("Undo_SectorDeleted"), deletion);
    }
}
