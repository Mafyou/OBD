namespace OBD.Mobile.Lib.Models;

/// <summary>What the toast says (<paramref name="Text"/>) and what its « Annuler » takes back.</summary>
public sealed record UndoOffer(string Text, UndoableChange Change);
