using System;
using System.Collections.Generic;

namespace Terra.Figures;

/// <summary>An object that goes with an activity (a ball, a chair, a book). Positions are in the figure's frame, metres.</summary>
public sealed class Prop
{
	public string Kind;

	public V3 Position;

	public Q Rotation = Q.Identity;

	/// <summary>Half extents for boxes, radius in X for balls.</summary>
	public V3 Size;

	public int Rgb = 0x808080;

	public int Rgb2 = 0x606060;
}

internal static class PropMeshes
{
	public static void Add(MeshBuilder mb, Prop p, int seg)
	{
		switch (p.Kind)
		{
		case "Ball":
			Ellipsoid(mb, "Ball", p.Position, p.Rotation, p.Size.X, p.Size.X, p.Size.X, mb.Material("PropBall", p.Rgb, 0.55), Math.Max(10, seg), 8);
			break;
		case "Book":
			mb.Box("BookCover", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropCover", p.Rgb, 0.8));
			mb.Box("BookPages", p.Position + p.Rotation.Rotate(new V3(0.004, 0, 0)), p.Rotation, p.Size.X - 0.004, p.Size.Y - 0.003, p.Size.Z * 0.82, mb.Material("PropPaper", 0xEFE9D8, 0.9));
			break;
		case "Phone":
			mb.Box("Phone", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropScreen", 0x16181C, 0.3, 0.2));
			break;
		case "Camera":
			mb.Box("Camera", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropCamera", 0x24262A, 0.45, 0.3));
			mb.Box("Lens", p.Position + p.Rotation.Rotate(new V3(0, p.Size.Y + 0.012, 0)), p.Rotation, p.Size.Z * 0.9, 0.014, p.Size.Z * 0.9, mb.Material("PropLens", 0x101215, 0.2, 0.5));
			break;
		case "Bag":
			mb.Box("Bag", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropFabric", p.Rgb, 0.85));
			mb.Box("BagHandle", p.Position + p.Rotation.Rotate(new V3(0, 0, p.Size.Z + 0.05)), p.Rotation, 0.012, 0.008, 0.05, mb.Material("PropFabric2", p.Rgb2, 0.85));
			break;
		case "Chair":
			Chair(mb, p);
			break;
		case "Bench":
			Bench(mb, p);
			break;
		case "Table":
			Table(mb, p);
			break;
		case "Laptop":
			mb.Box("LaptopBase", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropMetal", 0xB9BCC0, 0.4, 0.8));
			V3 hinge = p.Position + p.Rotation.Rotate(new V3(0, p.Size.Y, p.Size.Z));
			Q open = p.Rotation * Q.RotX(-15.0 * M.Deg);
			mb.Box("LaptopScreen", hinge + open.Rotate(new V3(0, 0.004, p.Size.Y)), open * Q.RotX(Math.PI / 2 * 0.0), p.Size.X, 0.004, p.Size.Y * 0.98, mb.Material("PropScreen", 0x16181C, 0.3, 0.2));
			break;
		case "Mat":
			mb.Box("Mat", p.Position, p.Rotation, p.Size.X, p.Size.Y, p.Size.Z, mb.Material("PropFabric", p.Rgb, 0.9));
			break;
		}
	}

	public static void Ellipsoid(MeshBuilder mb, string name, V3 c, Q rot, double rx, double ry, double rz, int mat, int seg, int rings)
	{
		V3 ex = rot.Rotate(V3.UnitX), ey = rot.Rotate(V3.UnitY), ez = rot.Rotate(V3.UnitZ);
		List<Ring> rs = new List<Ring>();
		for (int k = 1; k < rings; k++)
		{
			double th = Math.PI * k / rings;
			rs.Add(new Ring { C = c + ez * (rz * Math.Cos(th)), Ex = ex, Ey = ey, Ax = rx * Math.Sin(th), Ay = ry * Math.Sin(th) });
		}
		mb.Tube(name, rs, seg, (i, k) => mat, true, true, c + ez * rz, c - ez * rz);
	}

	private static void Chair(MeshBuilder mb, Prop p)
	{
		// Size = half extents of the seat (x width, y depth) and z = seat height above the floor; Position = centre of the seat top.
		int wood = mb.Material("PropWood", p.Rgb, 0.7);
		double hx = p.Size.X, hy = p.Size.Y, h = p.Size.Z;
		Q r = p.Rotation;
		V3 top = p.Position;
		mb.Box("ChairSeat", top + r.Rotate(new V3(0, 0, -0.015)), r, hx, hy, 0.015, wood);
		double lw = 0.018;
		for (int sx = -1; sx <= 1; sx += 2)
		{
			for (int sy = -1; sy <= 1; sy += 2)
			{
				V3 lp = top + r.Rotate(new V3(sx * (hx - lw), sy * (hy - lw), -0.03 - (h - 0.03) / 2));
				mb.Box("ChairLeg", lp, r, lw, lw, (h - 0.03) / 2, wood);
			}
		}
		mb.Box("ChairBack", top + r.Rotate(new V3(0, -(hy - 0.012), 0.20)), r, hx, 0.012, 0.20, wood);
	}

	private static void Bench(MeshBuilder mb, Prop p)
	{
		int wood = mb.Material("PropWood", p.Rgb, 0.7);
		int metal = mb.Material("PropMetal2", p.Rgb2, 0.5, 0.6);
		double hx = p.Size.X, hy = p.Size.Y, h = p.Size.Z;
		Q r = p.Rotation;
		V3 top = p.Position;
		mb.Box("BenchSeat", top + r.Rotate(new V3(0, 0, -0.02)), r, hx, hy, 0.02, wood);
		for (int sx = -1; sx <= 1; sx += 2)
		{
			mb.Box("BenchLeg", top + r.Rotate(new V3(sx * (hx - 0.06), 0, -0.04 - (h - 0.04) / 2)), r, 0.025, hy * 0.9, (h - 0.04) / 2, metal);
		}
	}

	private static void Table(MeshBuilder mb, Prop p)
	{
		int wood = mb.Material("PropWood", p.Rgb, 0.7);
		double hx = p.Size.X, hy = p.Size.Y, h = p.Size.Z;
		Q r = p.Rotation;
		V3 top = p.Position;
		mb.Box("TableTop", top + r.Rotate(new V3(0, 0, -0.015)), r, hx, hy, 0.015, wood);
		double lw = 0.02;
		for (int sx = -1; sx <= 1; sx += 2)
		{
			for (int sy = -1; sy <= 1; sy += 2)
			{
				mb.Box("TableLeg", top + r.Rotate(new V3(sx * (hx - lw - 0.02), sy * (hy - lw - 0.02), -0.03 - (h - 0.03) / 2)), r, lw, lw, (h - 0.03) / 2, wood);
			}
		}
	}
}
