using System;
using Rhino;
using RhinoSunObject = Rhino.Render.Sun;
using Terra.RhinoBuild;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>Moves the document's Rhino sun to a moment (compile-only shell; the numbers come from SunHostValues).</summary>
public static class RhinoSunApply
{
	private const string PreviousKey = "Terra.Sun.Previous";

	/// <summary>Sets the sun of the document: manual control with the azimuth and altitude from the SPA, the place, time zone and clock for display, and the north. The previous settings are kept once in the document text so that Restore can bring them back.</summary>
	public static bool Apply(RhinoDoc doc, SunHostValues v)
	{
		RhinoSunObject sun = doc.Lights.Sun;
		if (sun == null)
		{
			return false;
		}
		SavePrevious(doc, sun);
		DocStateUndo.RememberSun(doc, "Terrain Builder sun");
		sun.Enabled = true;
		sun.Latitude = v.Latitude;
		sun.Longitude = v.Longitude;
		sun.TimeZone = v.ZoneHours;
		sun.DaylightSavingOn = v.DaylightMinutes != 0;
		sun.DaylightSavingMinutes = Math.Abs(v.DaylightMinutes);
		sun.North = v.NorthDeg;
		sun.SetDateTime(v.Local, DateTimeKind.Local);
		sun.ManualControlOn = true;
		sun.Azimuth = v.Azimuth;
		sun.Altitude = v.Altitude;
		sun.Intensity = Math.Max(0.0, Math.Min(1.0, v.Intensity));
		doc.Lights.Skylight.Enabled = true;
		doc.Views.Redraw();
		return true;
	}

	private static void SavePrevious(RhinoDoc doc, RhinoSunObject sun)
	{
		string existing = doc.Strings.GetValue(PreviousKey);
		if (!string.IsNullOrEmpty(existing))
		{
			return;
		}
		string text = string.Join(";", new[]
		{
			sun.Enabled ? "1" : "0", sun.ManualControlOn ? "1" : "0", F(sun.Azimuth), F(sun.Altitude), F(sun.North), F(sun.Latitude), F(sun.Longitude), F(sun.TimeZone), sun.DaylightSavingOn ? "1" : "0", sun.DaylightSavingMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture), F(sun.Intensity),
		});
		DocStateUndo.Remember(doc, "Terrain Builder sun", PreviousKey);
		doc.Strings.SetString(PreviousKey, text);
	}

	private static string F(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

	/// <summary>True when Restore has something to bring back.</summary>
	public static bool CanRestore(RhinoDoc doc)
	{
		return !string.IsNullOrEmpty(doc.Strings.GetValue(PreviousKey));
	}

	/// <summary>Brings back the sun as it was before the plug-in first moved it.</summary>
	public static bool Restore(RhinoDoc doc)
	{
		string text = doc.Strings.GetValue(PreviousKey);
		RhinoSunObject sun = doc.Lights.Sun;
		if (string.IsNullOrEmpty(text) || sun == null)
		{
			return false;
		}
		string[] p = text.Split(';');
		if (p.Length < 11)
		{
			return false;
		}
		DocStateUndo.RememberSun(doc, "Terrain Builder sun");
		Func<string, double> d = s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
		sun.Latitude = d(p[5]);
		sun.Longitude = d(p[6]);
		sun.TimeZone = d(p[7]);
		sun.DaylightSavingOn = p[8] == "1";
		sun.DaylightSavingMinutes = (int)d(p[9]);
		sun.North = d(p[4]);
		sun.Intensity = d(p[10]);
		if (p[1] == "1")
		{
			sun.ManualControlOn = true;
			sun.Azimuth = d(p[2]);
			sun.Altitude = d(p[3]);
		}
		else
		{
			sun.ManualControlOn = false;
		}
		sun.Enabled = p[0] == "1";
		DocStateUndo.Remember(doc, "Terrain Builder sun", PreviousKey);
		doc.Strings.Delete(PreviousKey);
		doc.Views.Redraw();
		return true;
	}
}
