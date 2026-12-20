using System.Collections.Generic;
using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;

namespace Terra.RhinoRender;

/// <summary>Draws the bounding box of every object in the colour of its level of detail (green full, yellow first, orange second, red proxy) until it is disabled. Nothing in the document is changed.</summary>
public sealed class RhinoLodConduit : DisplayConduit
{
	private static readonly Color[] Colours = { Color.FromArgb(46, 160, 67), Color.FromArgb(214, 180, 20), Color.FromArgb(230, 120, 20), Color.FromArgb(200, 40, 40) };

	private readonly List<(BoundingBox box, int level)> _items = new List<(BoundingBox, int)>();

	public void Add(BoundingBox box, int level)
	{
		_items.Add((box, level));
	}

	protected override void PostDrawObjects(DrawEventArgs e)
	{
		foreach ((BoundingBox box, int level) item in _items)
		{
			e.Display.DrawBox(item.box, Colours[System.Math.Max(0, System.Math.Min(3, item.level))], 3);
		}
	}

	protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
	{
		foreach ((BoundingBox box, int level) item in _items)
		{
			e.IncludeBoundingBox(item.box);
		}
	}
}
