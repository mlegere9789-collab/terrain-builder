using System;
using System.IO;
using Terra.AppControl;

namespace Terra.Plugin;

/// <summary>
/// The short report on the signing state of the plug-in's own files (AUD-2 B-1). It is written when the plug-in loaded but its files carry no signature (so nothing is wrong yet, but a
/// computer that enforces App Control for Business would refuse them), and is shown by TerrainAbout, TerrainSelfTest and the command TerrainDiagnose. It never blocks anything and never throws.
/// </summary>
internal static class StartupReport
{
	/// <summary>The text of the report for the plug-in folder (no failure), in the language asked for.</summary>
	public static string Build(string folder, bool french)
	{
		return LoadDiagnostic.Report(folder, null, LoadDiagnostic.Inspect(folder), french, DateTime.UtcNow, Terra.Core.ProductVersion.Full);
	}

	/// <summary>True when at least one of the plug-in's own program files carries no signature (or is unreadable).</summary>
	public static bool AnyUnsigned(string folder, out int ours, out int signed)
	{
		LoadDiagnostic.Count(LoadDiagnostic.Inspect(folder), out ours, out signed, out int unreadable);
		return ours > signed;
	}

	/// <summary>One line on the command line: how many of Terrain Builder's files carry a signature, and where the details are.</summary>
	public static void PrintSigningLine()
	{
		try
		{
			bool unsigned = AnyUnsigned(TerraPlugin.PluginFolder(), out int ours, out int signed);
			Rhino.RhinoApp.WriteLine(Terra.UI.Loc.F(unsigned ? "diag.line.unsigned" : "diag.line.signed", signed, ours));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
		{
		}
	}

	/// <summary>Writes the report file when some file is unsigned and the file is missing or older than the plug-in. Silent otherwise.</summary>
	public static void WriteWhenUnsigned(string folder, bool french)
	{
		try
		{
			if (string.IsNullOrEmpty(folder) || !AnyUnsigned(folder, out _, out _))
			{
				return;
			}
			string path = LoadDiagnostic.ReportPath();
			if (path.Length > 0 && File.Exists(path) && File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(typeof(TerraPlugin).Assembly.Location))
			{
				return;
			}
			LoadDiagnostic.Write(Build(folder, french));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
		{
		}
	}
}
