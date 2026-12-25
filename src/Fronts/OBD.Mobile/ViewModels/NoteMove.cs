namespace OBD.Mobile.ViewModels;

/// <summary>
/// The move of a note or a visual to another sector, the same from both of their pages: the sector is chosen in a
/// popup, the note moves at once, and a toast says where, with « Annuler ».
/// </summary>
internal static class NoteMove
{
    /// <param name="note">The note on screen: its sector follows the move, and the way back.</param>
    /// <param name="movedFormat">The text of the toast, where {0} is the name of the sector.</param>
    public static async Task AskAsync(Note note, ISectorService sectorService, INoteService noteService, IUndoService undoService, string movedFormat)
    {
        var from = note.SectorId;
        var targets = MoveTargets.Of(await sectorService.GetAllAsync(), from);
        if (targets.IsEmpty)
        {
            await Dialogs.AlertAsync(
                AppResources.GetString("Move_NoOtherSectorTitle"),
                AppResources.GetString("Move_NoOtherSectorMessage"),
                AppResources.GetString("Common_Ok"));
            return;
        }

        var chosen = await Dialogs.ChooseAsync(AppResources.GetString("Move_Title"), AppResources.GetString("Common_Cancel"), null, [.. targets.Names]);
        if (targets.Named(chosen) is not { } target || await noteService.MoveAsync(note.Id, target.Id) is not { } move)
            return;

        note.SectorId = target.Id;
        // The name of the sector only: the note may be a sensitive one, the toast says nothing of it
        await undoService.OfferAsync(AppResources.GetString(movedFormat, MoveTargets.ToastName(target)), move.Then(() => note.SectorId = from));
    }
}
