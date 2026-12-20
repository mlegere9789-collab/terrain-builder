using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Rhino;
using Rhino.DocObjects;
using Terra.Flora;

namespace Terra.RhinoFlora;

/// <summary>The render materials of trees and lawns (one per material slot), created once per document.</summary>
public static class FloraMaterials
{
	private static string NameOf(Slot s)
	{
		return "Terrain Flora - " + s.ToString();
	}

	private static Color ColourOf(Slot s)
	{
		switch (s)
		{
			case Slot.Bark:
				return Color.FromArgb(0x6A, 0x58, 0x48);
			case Slot.Leaf:
				return Color.FromArgb(0x4F, 0x7A, 0x32);
			case Slot.Needle:
				return Color.FromArgb(0x2E, 0x5A, 0x3A);
			case Slot.Flower:
				return Color.FromArgb(0xF6, 0xC6, 0xD4);
			case Slot.Fruit:
				return Color.FromArgb(0xC2, 0x3B, 0x2A);
			case Slot.Grass:
				return Color.FromArgb(0x3F, 0x8F, 0x3F);
			default:
				return Color.FromArgb(0x70, 0x60, 0x50);
		}
	}

	private static LeafKind? KindOf(Slot s)
	{
		switch (s)
		{
			case Slot.Leaf:
				return LeafKind.Broad;
			case Slot.Needle:
				return LeafKind.Needle;
			case Slot.Flower:
				return LeafKind.Broad;
			default:
				return null;
		}
	}

	/// <summary>Index of the material for a slot, creating it (with a leaf-shaped transparency map for foliage) when the document has none yet.</summary>
	public static int Index(RhinoDoc doc, Slot slot)
	{
		int found = doc.Materials.Find(NameOf(slot), true);
		if (found >= 0)
		{
			return found;
		}
		Material m = new Material();
		m.Name = NameOf(slot);
		m.DiffuseColor = ColourOf(slot);
		m.Shine = (slot == Slot.Fruit) ? 0.5 : 0.05;
		LeafKind? kind = KindOf(slot);
		if (kind.HasValue)
		{
			try
			{
				string dir = Path.Combine(Path.GetTempPath(), "TerrainFlora");
				Directory.CreateDirectory(dir);
				string file = Path.Combine(dir, "leaf-" + kind.Value.ToString().ToLowerInvariant() + ".png");
				if (!File.Exists(file))
				{
					File.WriteAllBytes(file, LeafTexture.Png(kind.Value, 128));
				}
				m.SetTransparencyTexture(file);
			}
			catch (Exception)
			{
				// without the texture the foliage is drawn as opaque cards; the material itself still works
			}
		}
		return doc.Materials.Add(m);
	}
}
