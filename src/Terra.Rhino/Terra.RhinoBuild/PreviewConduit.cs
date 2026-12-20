using System.Collections.Generic;
using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;

namespace Terra.RhinoBuild;

public sealed class PreviewConduit : DisplayConduit
{
	private DisplayMaterial? _previewMat;

	private DisplayMaterial? _ghostMat;

	private Color _ghostMatColor;

	private double _ghostMatTransparency = -1.0;

	public Mesh? Preview { get; set; }

	public Mesh? HeatMap { get; set; }

	public Mesh? Ghost { get; set; }

	public Color GhostColor { get; set; } = Color.FromArgb(230, 120, 40);


	public double GhostTransparency { get; set; } = 0.55;


	public List<Point3d>? ProbeLine { get; set; }

	public List<(double d, double z)>? ProbeProfile { get; set; }

	public string ProbeText { get; set; } = "";


	public Color WireColor { get; set; } = Color.FromArgb(60, 90, 140);


	protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
	{
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		if (Preview != null)
		{
			e.IncludeBoundingBox(((GeometryBase)Preview).GetBoundingBox(false));
		}
		if (HeatMap != null)
		{
			e.IncludeBoundingBox(((GeometryBase)HeatMap).GetBoundingBox(false));
		}
		if (Ghost != null)
		{
			e.IncludeBoundingBox(((GeometryBase)Ghost).GetBoundingBox(false));
		}
	}

	protected override void PostDrawObjects(DrawEventArgs e)
	{
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Expected O, but got Unknown
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Expected O, but got Unknown
		if (_previewMat == null)
		{
			_previewMat = new DisplayMaterial(Color.FromArgb(180, 200, 190), 0.4);
		}
		if (_ghostMat == null || _ghostMatColor != GhostColor || _ghostMatTransparency != GhostTransparency)
		{
			_ghostMat = new DisplayMaterial(GhostColor, GhostTransparency);
			_ghostMatColor = GhostColor;
			_ghostMatTransparency = GhostTransparency;
		}
		if (Preview != null)
		{
			e.Display.DrawMeshShaded(Preview, _previewMat);
			e.Display.DrawMeshWires(Preview, WireColor);
		}
		if (HeatMap != null)
		{
			e.Display.DrawMeshFalseColors(HeatMap);
		}
		if (Ghost != null)
		{
			e.Display.DrawMeshShaded(Ghost, _ghostMat);
			e.Display.DrawMeshWires(Ghost, Color.FromArgb(150, GhostColor));
		}
		if (ProbeLine != null && ProbeLine.Count > 1)
		{
			e.Display.DrawPolyline((IEnumerable<Point3d>)ProbeLine, Color.Red, 3);
		}
	}

	public void Close()
	{
		((DisplayConduit)this).Enabled = false;
		DisplayMaterial? previewMat = _previewMat;
		if (previewMat != null)
		{
			previewMat.Dispose();
		}
		_previewMat = null;
		DisplayMaterial? ghostMat = _ghostMat;
		if (ghostMat != null)
		{
			ghostMat.Dispose();
		}
		_ghostMat = null;
	}

	protected override void DrawForeground(DrawEventArgs e)
	{
		if (ProbeProfile != null)
		{
			SectionProbe.DrawGraph(e.Display, e.Viewport.Bounds, ProbeProfile, ProbeText);
		}
	}
}
