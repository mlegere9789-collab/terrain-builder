using System;
using System.Globalization;

namespace Terra.Core;

public static class WorkMessages
{
	private static string N(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	private static string S(double v)
	{
		return v.ToString("F0", CultureInfo.InvariantCulture);
	}

	public static Msg W397(string stage, double seconds)
	{
		return new Msg("W397", Severity.Warn, "This step is taking long: converting a large terrain to Rhino geometry (especially a Brep of 100,000 faces or more) can take minutes.", stage + ": " + S(seconds) + " s so far", "Press Esc to stop it; the document has not been changed yet.");
	}

	public static Msg W398(string step)
	{
		return new Msg("W398", Severity.Warn, "The step that was running cannot be interrupted: it finishes in the background and its result is discarded.", step, "Nothing was added to the document. Wait a moment before you start the command again.");
	}

	public static Msg? W399(long faces, bool brep, int autoBrepMaxFaces)
	{
		if (!brep || faces < 50000)
		{
			return null;
		}
		return new Msg("W399", Severity.Warn, "Converting this many faces to a Brep can take several minutes (open item R-03).", N(faces) + " faces; Solid.AutoBrepMaxFaces = " + N(autoBrepMaxFaces), "Esc stops it before the document is touched. Output = Mesh skips the Brep; Output = Auto makes a Brep only up to that many faces.");
	}

	public static Msg I397(string stage)
	{
		return new Msg("I397", Severity.Info, "The conversion was stopped with Esc and the document was not changed.", stage, "Run the command again when you are ready.");
	}

	public static Msg E397(string stage, string detail)
	{
		return new Msg("E397", Severity.Block, "The conversion to Rhino geometry failed and the document was not changed.", stage + ": " + detail, "Use Output = Mesh, or reduce the area; the details are in the log.");
	}

	public static Msg For(Exception ex, string stage)
	{
		if (!(ex is TerraException ex2))
		{
			if (ex is OperationCanceledException)
			{
				return I397(stage);
			}
			return E397(stage, ex.Message);
		}
		return ex2.Msg;
	}
}
