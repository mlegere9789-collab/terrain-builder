using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>A temporary display of the Sun's direction (an arrow from the model's centre towards the Sun, with a label) while a dialog or an option loop is open. Nothing is added to the document.</summary>
public sealed class RhinoSunConduit : DisplayConduit
{
	private Point3d _center;
	private double _length;
	private Vector3d _dir;
	private string _label = "";

	public void Set(Vec3 center, double length, Vec3 direction, string label)
	{
		_center = new Point3d(center.X, center.Y, center.Z);
		_length = length;
		_dir = new Vector3d(direction.X, direction.Y, direction.Z);
		_label = label;
	}

	protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
	{
		base.CalculateBoundingBox(e);
		e.IncludeBoundingBox(new BoundingBox(_center, _center + _dir * _length));
	}

	protected override void DrawForeground(DrawEventArgs e)
	{
		if (_length <= 0.0)
		{
			return;
		}
		Point3d tip = _center + _dir * _length;
		e.Display.DrawArrow(new Line(tip, _center), Color.Goldenrod, 0.0, _length * 0.08);
		e.Display.DrawPoint(tip, PointStyle.RoundSimple, 8, Color.Goldenrod);
		e.Display.Draw2dText(_label, Color.Black, tip, true, 14);
	}
}
