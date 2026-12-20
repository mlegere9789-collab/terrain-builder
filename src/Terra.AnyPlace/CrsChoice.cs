using System.Collections.Generic;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>How a model coordinate system was decided.</summary>
public enum CrsSource
{
	/// <summary>The user typed or picked it.</summary>
	Named,
	/// <summary>Read from the data itself (file header, sidecar, provider metadata).</summary>
	FromData,
	/// <summary>The user asked for "automatic": a UTM/UPS zone computed from the position.</summary>
	AutoUtm
}

/// <summary>A decided coordinate system with the reasons and the warnings to show the user.</summary>
public sealed class CrsChoice
{
	public string Epsg { get; }

	public string Label { get; }

	public CrsSource Source { get; }

	public string Reason { get; }

	public IReadOnlyList<Msg> Warnings { get; }

	/// <summary>Largest departure of the projection's scale factor from the central-meridian value inside the box, in parts per million (0 for non UTM choices).</summary>
	public double MaxScaleVariationPpm { get; }

	public CrsChoice(string epsg, string label, CrsSource source, string reason, IReadOnlyList<Msg> warnings, double maxScaleVariationPpm)
	{
		Epsg = epsg;
		Label = label;
		Source = source;
		Reason = reason;
		Warnings = warnings ?? new Msg[0];
		MaxScaleVariationPpm = maxScaleVariationPpm;
	}

	public override string ToString()
	{
		return Epsg + " (" + Label + ")";
	}
}
