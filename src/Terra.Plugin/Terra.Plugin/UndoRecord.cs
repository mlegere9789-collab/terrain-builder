using Rhino;
using Rhino.Commands;
using Terra.Core;

namespace Terra.Plugin;

/// <summary>
/// The one place that opens a named undo record (QC-4 m-5). RhinoCommon's <c>RhinoDoc.BeginUndoRecord</c> is for changes made outside a command: inside a running command it returns 0 ("undo information is already
/// being recorded") and the name is not used. A command of this plug-in is ONE undo step that Rhino names after the command, so the Edit > Undo entry reads "TerrainBuild", not a sentence, and one Undo takes the
/// whole result back (step CO-18 of RHINO_VERIFICATION.md checks what really shows). This helper keeps that fact in one place: outside a command (a Grasshopper component, a script run from Idle) the record is
/// opened with the localised name from the string table; inside one it returns 0 without asking Rhino, and every caller already ends a record only when the number is not 0.
/// </summary>
internal static class UndoRecord
{
	/// <summary>Opens the record named by the string-table key; 0 inside a running command.</summary>
	public static uint Begin(RhinoDoc doc, string nameKey)
	{
		if (doc == null || Command.InCommand())
		{
			return 0u;
		}
		return doc.BeginUndoRecord(Terra.Core.Localization.T(nameKey));
	}

	/// <summary>Ends a record opened by <see cref="Begin"/>; nothing when it returned 0.</summary>
	public static void End(RhinoDoc doc, uint id)
	{
		if (id != 0u && doc != null)
		{
			doc.EndUndoRecord(id);
		}
	}
}
